using System.IO;
using System.Runtime.InteropServices;

internal static class PdfSpool
{
    [ComImport, Guid("5ab89b06-8194-425f-ab3b-d7a96e350161"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IJob
    {
        void Cancel();
        void GetJobStatus(out JobStatus status);
    }
    [StructLayout(LayoutKind.Sequential)]
    private struct JobStatus { public uint JobId, CurrentDocument, CurrentPage, CurrentPageTotal, Completion; public int HResult; }
    [ComImport, Guid("7a77dc5f-45d6-4dff-9307-d8cb846347ca"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IStream
    {
        void Read(IntPtr buffer, uint count, out uint read);
        void Write([MarshalAs(UnmanagedType.LPArray, SizeParamIndex = 1)] byte[] bytes, uint count, out uint written);
        void Close();
    }
    [DllImport("XpsPrint.dll", CharSet = CharSet.Unicode, PreserveSig = false)]
    private static extern void StartXpsPrintJob(string printer, string name, string output, IntPtr progress, IntPtr completion,
        IntPtr pages, uint count, out IJob job, out IStream document, IntPtr ticket);
    public static void Print(string xps, string output)
    {
        using var done = new EventWaitHandle(false, EventResetMode.ManualReset);
        StartXpsPrintJob("Microsoft Print to PDF", "Worksheet acceptance", Path.GetFullPath(output), IntPtr.Zero,
            done.SafeWaitHandle.DangerousGetHandle(), IntPtr.Zero, 0, out var job, out var stream, IntPtr.Zero);
        try
        {
            using var input = File.OpenRead(xps);
            var buffer = new byte[65536]; int count;
            while ((count = input.Read(buffer)) != 0)
            {
                stream.Write(buffer, (uint)count, out uint written);
                if (written != count) throw new IOException("Partial printer write.");
            }
            stream.Close();
            if (!done.WaitOne(TimeSpan.FromSeconds(60))) { job.Cancel(); throw new TimeoutException("The PDF printer did not finish."); }
            job.GetJobStatus(out var status);
            if (status.Completion != 1) throw new IOException($"PDF print job failed (0x{status.HResult:X8}).");
            using var pdf = File.OpenRead(output);
            var sig = new byte[5]; pdf.ReadExactly(sig);
            if (!sig.AsSpan().SequenceEqual("%PDF-"u8)) throw new IOException("Invalid PDF output.");
        }
        finally { Marshal.ReleaseComObject(stream); Marshal.ReleaseComObject(job); }
    }
}
