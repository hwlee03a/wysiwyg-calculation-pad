# 개인용 공학 계산지의 C# · WPF 구현 계획

**첫 버전의 배포 목표는 소스 폴더를 Windows 회사 PC로 복사한 뒤, 일반 Windows용 .NET SDK와 PowerShell만으로 빌드하고 실행하는 것이다.** 기본 구성의 직접·전이 외부 NuGet 패키지 목표는 모두 0개다. 첫 버전에 사용자 함수, 기본 기호 계산, 단위 보완, WYSIWYG 수식 편집, 회전·줌 가능한 3D 표면, 로컬 저장과 PDF 인쇄를 포함한다. 기능별 판정 예제는 [기능 체크리스트](MATHCAD_FEATURE_CHECKLIST.md), 단위 범위는 [단위 카탈로그](ENGINEERING_UNITS.md)를 쓴다.

## 개발 및 회사 PC의 기준

| 항목 | 결정 |
|---|---|
| 대상 | Windows용 .NET 10 LTS. 계산 프로젝트는 `net10.0`, 화면은 `net10.0-windows`와 `UseWPF=true`를 쓴다. 기존 PC에 설치된 최신 SDK 버전과 회사에 전달할 앱의 대상 버전을 독립적으로 관리한다. [지원 정책](https://dotnet.microsoft.com/en-us/platform/support/policy/dotnet-core) · [WPF 프로젝트 설정](https://learn.microsoft.com/en-us/dotnet/core/project-sdk/msbuild-props-desktop) |
| 회사 PC | 우선 기준은 Windows용 .NET 10 SDK와 함께 설치되는 .NET 10 참조 팩 및 Windows Desktop 런타임이다. 회사 SDK 버전은 미확인이다. 새 SDK로 이전 대상을 빌드할 때 해당 참조 팩이 없으면 최초 restore에서 사내 NuGet 피드 또는 SDK 설치본이 필요할 수 있다. |
| 개인 PC | 2026-11-28 확인 결과 SDK는 11.0.100이고 .NET 10.0.15의 Core 및 WindowsDesktop 참조 팩과 런타임이 있다. 구현 첫 단계에 같은 소스를 이 PC와 깨끗한 Windows용 10 SDK 환경에서 각각 확인한다. |
| 도구 | 일반 SDK의 MSBuild와 WPF를 사용한다. Visual Studio IDE, 추가 workload, Node, Python 및 pip 설치를 빌드 단계에 넣지 않는다. 두 PC에 있는 Python은 개발자가 독립적으로 계산값을 대조할 때만 선택해 사용한다. |

## 사용할 라이브러리와 직접 구현할 부분

| 영역 | 첫 버전 선택 | 우리 코드의 책임 |
|---|---|---|
| 계산·기호 | `System.Math`, `System.Numerics.BigInteger` | 수치는 주로 double, 기호식의 유리수 계수는 정수 분자·분모로 보존한다. 하나의 수식 트리를 대상으로 수치 평가, 함수 인수 바인딩, 범위를 정한 기호 변환을 작성한다. |
| 단위·상수 | `System.Text.Json`과 소스에 포함할 선언형 카탈로그 | 안정적인 항목 ID, 기호, 한영 이름·별칭, 차원, 배율, 오프셋, 표준값 출처를 보관한다. 단위 정의와 곱·몫·거듭제곱 규칙을 분리한다. 속도 단위의 모든 조합을 개별 함수로 구현할 필요가 없다. |
| 문서·수식 편집 | WPF `FrameworkElement`, `DrawingContext`, `FormattedText`, 글리프 또는 벡터 경로 | 수식을 측정해 기준선·폭·높이·각 입력칸의 위치를 정한다. 같은 배치 결과를 그리기, 커서 이동, 마우스 선택, 인쇄에 사용한다. 기본 Windows 글꼴로 수학 기호와 한글을 확인한다. 큰 괄호는 크기에 맞는 글리프 또는 벡터로 그린다. |
| 3D | WPF `Viewport3D`, `MeshGeometry3D`, `OrthographicCamera` | 격자 샘플링, 삼각형 생성, 축 눈금·단위, 마우스 카메라 조작을 작성한다. 직교 투영을 기본으로 정해 원근에 따른 크기 왜곡을 줄인다. [Microsoft WPF 3D](https://learn.microsoft.com/en-us/dotnet/desktop/wpf/graphics-multimedia/3-d-graphics-overview) |
| 저장·출력 | `System.IO`, `System.Text.Json`, WPF `DocumentPaginator`, `PrintDialog` | 문서 저장은 버전 있는 JSON, PDF는 Windows 인쇄 대화상자에서 Microsoft Print to PDF를 선택하는 방식이다. 이 프린터는 회사 PC에서 별도로 사용 가능해야 한다. 현재 시점의 그래프를 인쇄 해상도로 렌더링하고 축·메모·수식은 페이지 배치에 맞춰 그린다. [WPF 인쇄](https://learn.microsoft.com/en-us/dotnet/desktop/wpf/documents/how-to-display-print-dialog) |
| 검증 | SDK 콘솔 프로젝트와 예제 JSON | 계산값·차원·기호식·저장 왕복·메시 생성 결과를 검사하고 실패 시 0 이외의 종료 코드를 돌려준다. WPF 키 입력·글꼴·PDF는 아래의 고정 계산지로 확인한다. |

**외부 패키지를 검토할 경계.** 앞서 거론한 UnitsNet은 기존 단위 간 환산을 제공하지만 결과 단위 보완과 편집기 후보 선택은 앱에서 담당해야 한다. 첫 버전은 자체 카탈로그를 사용한다. HelixToolkit.Wpf의 대화형 카메라 대신 기본 WPF 카메라 조작 세 가지로 범위를 한정한다. 기호 계산이 일반 인수분해·적분·방정식 풀이까지 커지면 AngouriMath를 기호 연산 프로젝트 한 곳에서 검토한다. 2.10.0의 NuGet 메타데이터에는 Antlr4.Runtime.Standard, GenericTensor, HonkSharp, PeterO.Numbers 등이 명시돼 있다. 그때 실제 대상 프레임워크로 복원해 전이 패키지 목록·라이선스를 확인하고 버전과 잠금 파일을 소스에 포함한다. [UnitsNet](https://github.com/angularsen/UnitsNet) · [Helix Toolkit](https://github.com/helix-toolkit/helix-toolkit) · [AngouriMath 패키지](https://www.nuget.org/packages/AngouriMath/2.10.0)

## 소스 구조와 계산 흐름

| 예정 경로 | 역할 |
|---|---|
| `WisywigMath.sln` | 아래 세 프로젝트를 CLI에서 한 번에 빌드한다. |
| `src/shared/Worksheet.Core/` | 수식·물리량·문서 모델, 단위 카탈로그 리소스, 수치·기호 평가, 그래프 샘플링, JSON 읽기·쓰기. WPF를 참조하지 않는다. |
| `src/windows/Worksheet.Wpf/` | Core를 참조한다. 워크시트 영역·수식 커서·자동완성, 3D 카메라, 인쇄 페이지를 소유한다. |
| `checks/Worksheet.Checks/` | Core를 실제 예제 문서로 호출하는 콘솔. `Cases/`에 입력과 기대 결과를 함께 둔다. |

화면 입력 → 수식 트리 → 문서 순서대로 정의 평가 → 값·차원 또는 오류 → 화면·그래프·인쇄 순으로 연결한다. 변수 `m`과 미터 `m`는 트리에서 다른 항목으로 기록한다. 분수의 배치와 괄호 모양은 편집 표기로 보존한다. 수치 계산이나 기호 단순화가 사용자가 입력한 원식을 덮어쓰지 않도록 원식과 결과를 구분한다.

## 구현 순서와 단계별 완료 조건

**SMath Studio 문서 열기는 v1 필수다.** 1단계에서 실제 일반·압축 계산지와 SMath 기준 결과를 확보하고, 2~4단계에서 단위·함수·배치를 각각 대조한다. 6단계에서 Ctrl+O → 편집·재계산 → 자체 형식 저장·재열기를 연결한다. 8단계 인수에는 SMath가 설치되지 않은 PC에서 같은 파일을 읽는 시험도 포함한다. [상세 인수 기준](DETAILED_IMPLEMENTATION_SPEC.md#smath-import)

| 단계 | 구현할 작업 | 단계가 끝났다고 판단할 기준 |
|---|---|---|
| 1. 빌드 골격과 기술 검증 | 세 프로젝트를 만들고, 빈 WPF 창에 상하 분수 하나와 고정된 삼각형 메시를 표시한다. 현재 시점의 그림을 PDF로 한 번 출력한다. | 깨끗한 SDK 환경에서 아래 CLI 절차가 성공한다. 한글 메모, 분수선, 3D 그림이 있는 PDF가 나온다. 회사 프린터 구성이 다르면 이때 확인한다. |
| 2. 물리량과 단위 | SI 기본 차원 지수·단위 배율을 구현한다. 결과 칸의 지정 단위로 원래 값을 나누고 남은 차원을 보완한다. 카탈로그를 분야별로 넣고 별칭 충돌·대소문자·오프셋을 검사한다. 절대온도와 온도차에 각각의 환산 규칙을 둔다. | `1 MPa`에 `kN`을 지정하면 `(1000/m²) · kN`, `N/mm²`를 지정하면 `1 N/mm²`이다. 그 압력에 `20 cm²`를 곱하면 `2 kN`이다. 카탈로그의 대표값과 잘못된 차원의 덧셈도 검사한다. |
| 3. 수치 계산지 | 상수·변수·함수·수식 트리를 평가한다. 영역의 위→아래, 같은 줄의 왼쪽→오른쪽 순서로 환경을 갱신한다. 초기에는 문서 전체를 다시 계산해도 된다. | `p(F,A) := F/A` 호출, 재정의, 미정의 변수, 영역 순서 변경과 실행 취소가 체크리스트대로 동작한다. 오류의 영향을 받은 답에는 이전 정상값이 남지 않는다. |
| 4. WYSIWYG 편집 | 키보드 입력을 수식 노드 편집으로 연결한다. 부분식 선택, 분자·분모·로그 밑 이동, 지수에서 빠져나오기, 괄호 자동 높이, 한글 메모, 영역 이동, 단위·상수 자동완성을 붙인다. | 분모만 바꿔 답을 갱신한다. `m`에서 방향키와 Enter/Tab은 선택한 후보를 확정하고 Esc는 입력한 철자를 변수로 남긴다. 단위 후보 확정과 변수 후보 확정을 각각 검사한다. 분수를 숫자로 바꾸면 바깥 괄호가 줄어든다. |
| 5. 기본 기호 연산 | 유리수 사칙·동류항 합치기, 다항식 전개, 공통인수 추출·제곱차 인수분해, 합·곱·몫·정수 거듭제곱·sin/cos/exp/ln의 미분과 연쇄법칙을 구현한다. 사용자 함수를 인수에 대입한 후 미분한다. | `(x+1)² → x²+2x+1`, `x²−1 → (x−1)(x+1)`, `f(t):=t²+1`의 도함수 `2t`를 얻는다. `x/x`는 0에서 정의되지 않으므로 조건 없이 1로 바꾸지 않는다. 지원 범위를 벗어난 요청은 원식과 사유를 표시한다. |
| 6. 저장·복원 | 문서 버전, 영역 위치, 원식, 단위·변수 ID, 선택한 분수·괄호 표기, 결과 단위, 그래프 정의와 카메라를 저장한다. 같은 디렉터리의 임시 파일에 쓰기를 마친 뒤 대상 파일을 교체한다. | 저장 후 다시 열어도 단위 선택과 표기가 같다. 입력을 고치면 결과가 갱신된다. 쓰기 실패 시 마지막 정상 파일을 열 수 있다. |
| 7. 대화형 3D 그래프 | 아래 계약에 따라 사용자 함수와 범위, 표면, 카메라, 단위가 달린 축을 연결한다. | 예제의 중심 압력이 2 MPa에서 3 MPa로 갱신된다. 회전·줌 중 함수 평가 횟수는 일정하며 새 값 적용과 재열기 뒤에 같은 시점을 유지한다. |
| 8. 인쇄와 회사 PC 인수 | 문서 전체에 용지 여백과 페이지 경계를 적용하고 출력 직전 최신 계산 결과와 그래프가 준비됐는지 확인한다. 새 경로에 소스를 복사해 동일한 CLI로 다시 빌드한다. | 두 페이지 PDF에 한글, 수식, 보완 단위와 조작한 3D 시점이 잘리지 않고 보인다. 외부 패키지 캐시를 비운 별도 경로에서 기본 빌드를 재현한다. |

**0.2.0 수식 편집 (#22–23).** WPF 입력기와 수식 뷰를 공통 이름 바인딩에 연결한다. 영어 삽입 메뉴 세 항목에 입력 순서를 표시하고 마우스와 키보드로 지수·이름용 아래첨자·이름용 위아래첨자를 삽입한다. 여러 글자 변수의 선언·참조를 강조하고 방향키와 Tab 또는 Enter로 후보를 선택한다. 두 호스트의 인수 검사에서 입력 순서와 단위가 있는 거듭제곱 결과를 확인했다. 기준선 XOR에는 [태그·테두리·배경 규칙](DETAILED_IMPLEMENTATION_SPEC.md#bit-operation)을 적용한다. [공통 인수 기준](DETAILED_IMPLEMENTATION_SPEC.md#scripted-variables)

**0.2.0 Insert 메뉴 (#24).** 좌/우형·사선형·상하형 분수와 소괄호·대괄호·중괄호를 제공한다. Windows 검사는 중첩 분수에 맞춘 괄호 높이와 긴 분자·분모에 맞춘 분수선 폭을 실제 레이아웃에서 측정한다. [메뉴 및 완료 기준](DETAILED_IMPLEMENTATION_SPEC.md#brackets-and-fractions)

## 3D 표면 그래프의 동작

- **입력.** `p(x,y) := p₀·(1−(x/L)²−(y/L)²)`, `L:=1 m`, `p₀:=2 MPa`를 사용한다. 계산지에서는 상수를 먼저 정의한다. 두 축 범위는 각각 −1 m부터 1 m, 축 표시 단위는 m·m·MPa로 정한다. 중심은 2 MPa, (1 m, 0 m)에서는 0 MPa다.
- **표면 생성.** 기본 격자는 65×65점으로 시작한다. 유효한 점만 있는 격자라면 4,225회 평가하고 삼각형 8,192개를 만든다. 정의역 오류나 비유한 값이 있는 삼각형은 건너뛴다. 연속 편집 중 오래 걸리는 계산은 취소하고 최신 입력의 결과만 UI 스레드에 반영한다.
- **조작.** 그래프 안에서 왼쪽 드래그는 중심점 주위 회전, 휠은 확대·축소, Shift+드래그는 평행 이동, 전체 맞춤은 기본 시점 복구로 정한다. 그래프 영역 자체는 테두리를 잡아 옮긴다. 회전·이동은 카메라 위치·방향을, 줌은 직교 카메라 폭을 바꾼다. 축의 물리적 값과 메시 샘플은 유지한다.
- **화면과 출력.** 함수나 범위가 바뀔 때만 표면 데이터를 갱신한다. 표시 단위만 바꾸면 저장된 물리량에서 축 표기를 환산한다. 카메라 중심·방향·배율을 문서에 저장한다. PDF는 그 시점의 표면과 축·단위를 한 영역으로 인쇄한다. 검사할 때는 기본 시점과 눈에 띄게 다른 각도로 돌려 둔다.

## 구현 후 사용할 명령줄 절차

아래 명령으로 구현된 솔루션을 빌드하고 계산지와 검사 프로그램을 실행한다. Windows 클라우드 실행 결과와 회사 PC 인수 상태는 [진행표](PROGRESS.md)에 기록한다.

```powershell
# 소스 폴더 최상위에서
dotnet --list-sdks
dotnet --list-runtimes
dotnet restore .\WisywigMath.sln
dotnet build .\WisywigMath.sln -c Release --no-restore
dotnet run --project .\checks\Worksheet.Checks -c Release --no-build
dotnet run --project .\src\windows\Worksheet.Wpf -c Release --no-build
```

**깨끗한 환경 검증.** 기존 사용자 패키지 캐시 삭제 대신 새 임시 패키지 폴더와 비어 있는 로컬 피드를 지정해 restore한다. 같은 프로젝트의 `bin`·`obj`가 없는 새 소스 복사본에서 시작한다. 대상 SDK·참조 팩이 설치된 Windows에서 이 절차가 통과해야 SDK 단독 빌드로 판정한다.

```powershell
$probeRoot = Join-Path ([IO.Path]::GetTempPath()) ([guid]::NewGuid().ToString())
$emptyFeed = New-Item -ItemType Directory -Path (Join-Path $probeRoot 'feed') -Force
dotnet restore .\WisywigMath.sln --source $emptyFeed.FullName --packages (Join-Path $probeRoot 'packages') -p:NuGetAudit=false
dotnet build .\WisywigMath.sln -c Release --no-restore
```

**소스 인계 범위.** 솔루션·프로젝트, C#/XAML, 카탈로그·예제 JSON, 이 계획과 체크리스트를 전달한다. 전달본이 `bin`, `obj`, 개인 PC 절대경로, 사용자 NuGet 캐시에 기대지 않는지 확인한다. 회사 SDK가 10 계열이면 해당 Windows SDK만으로 검증하고, 11 계열만 있으면 먼저 10 대상 팩과 10 Desktop 런타임 유무를 확인한다. PDF 프린터가 비활성화된 회사 환경은 인쇄 미리보기와 실제 파일 출력의 검증 결과를 따로 기록한다.
