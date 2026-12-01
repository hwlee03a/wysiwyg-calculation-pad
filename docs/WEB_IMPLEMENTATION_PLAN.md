# 웹 계산지 구현 계획

목표는 같은 계산지를 Windows 앱과 브라우저에서 열고, 같은 수식을 고치고, 같은 결과를 얻는 것이다. Windows는 WPF를 유지한다. 웹은 GitHub Pages에서 정적 파일을 받아 실행하는 독립형 Blazor WebAssembly 앱으로 만든다. 모든 수식, 문서 바이트와 중간값은 사용자 장치에서 처리한다. 두 제품의 UI와 계산 진단은 영어로 제공하고, 사용자가 입력한 메모의 언어는 보존한다.

웹 계산지는 다중 영역 편집, 로컬 파일 열기·저장, 3D 표면 및 페이지 인쇄를 제공한다. 원래 계획한 모듈 경계와 인수 기준은 아래에 기록하고, 호스트별 검사 상태는 진행표에서 관리한다. [진행표](../PROGRESS.md) · [소스 ZIP에서 빌드하는 방법](../README.md#build-the-wpf-application-from-the-source-zip)

## 1. 코드 소유권과 빌드 경계

| 기능 | 공통으로 유지하는 코드 | WPF가 담당 | 웹이 담당 |
|---|---|---|---|
| 문서와 수식 편집 | `Sheet`, `Region`, `Expr`, 파싱, 이름 바인딩, 선택한 하위 트리 읽기·교체 | XAML, 슬롯 선택, WPF 입력·IME·클립보드 | Razor 입력, 종이 뷰, DOM 슬롯 선택·키 탐색·드래그 |
| 계산과 단위 | 위치순 정의, 함수·기호 계산, 단위 카탈로그·차원·결과 문자열, 취소 | 계산 예약·결과 표시 | WASM에서 같은 C# 엔진 실행. 표면 또는 32개 이상 영역은 Web Worker에서 계산 |
| 파일 | 같은 스키마·검증, SMath 해석·압축 해제, 미지원 XML 보존 | 파일 대화상자, 경로, 안전한 파일 교체 | 로컬 파일 선택·메모리 스트림·다운로드 |
| 그래프와 출력 | 표면 샘플링, 삼각형, 축 단위, 카메라·용지 모델 | Viewport3D, FixedDocument, 프린터 | WebGL 2 또는 Canvas 2D, 인쇄용 DOM, 브라우저 인쇄 대화상자 |

- [Worksheet.Core](../src/shared/Worksheet.Core)는 두 앱이 직접 참조하는 .NET 10 라이브러리다. 단위표는 어셈블리에 포함한다. [Worksheet.Wpf](../src/windows/Worksheet.Wpf)와 [Worksheet.Web](../src/web/Worksheet.Web)의 상대 참조는 각각 `../../shared/Worksheet.Core/Worksheet.Core.csproj`다. 호스트끼리 참조하는 프로젝트는 없다.
- Windows 빌드의 진입점은 루트의 `WisywigMath.sln`이다. 코어·WPF·두 검사 프로젝트가 들어 있다. 웹은 별도의 프로젝트로 복원·게시한다. WebAssembly 패키지 피드는 `src/web/NuGet.Config`에만 두어 Windows의 SDK 팩 기반 복원을 유지한다.
- Pages는 게시된 `wwwroot/`만 정적으로 제공한다. 브라우저가 같은 출처에서 런타임과 앱 파일을 로드하면 이후 계산에 서버가 필요하지 않다. 수식·메모·파일 이름·결과를 URL, 요청 본문, 외부 로그에 기록하지 않는다. 계산용 서버, SignalR 연결, 원격 변환 서비스는 사용하지 않는다.

## 2. 현재 공통 API와 데이터 계약

표의 이름과 대소문자는 C# 코드 기준이다. `.wmws`의 JSON 속성은 camelCase다. GUID는 문서 안에서 같은 영역을 다시 찾는 키다. 계산 결과와 선택 상태는 저장 후 다시 생성한다. [문서 모델과 검증](../src/shared/Worksheet.Core/Documents/Sheet.cs) · [계산 진입점](../src/shared/Worksheet.Core/Documents/Calculation.cs)

| 생산자 → 소비자 | 전달 변수와 타입 | 의미와 호출 규칙 |
|---|---|---|
| 문서 → 편집기·계산기 | `Sheet.DocumentId: Guid`, `FormatId: string = "wmws"`, `SchemaVersion: int = 1 또는 2`, `CatalogVersion: int = 1`, `Page: PageSettings`, `Regions: Region[]` | `Sheet.Blank()`로 새 문서를 만든다. 영역 배열과 AST는 변경하지 않고 새 스냅샷을 만든다. 기존 영역은 `Sheet.Replace(region)`로 교체한다. |
| 용지 → 화면·인쇄 | `WidthMm, HeightMm, MarginMm: double` 기본값 210, 297, 8.5 | 저장 단위는 mm. `Width, Height, Margin`은 96 DIP/in 기준이다. 논리 좌표 1 DIP를 배율 1에서 CSS 1 px에 대응시킨다. |
| 영역 → 편집·평가 | `Id: Guid`, `Kind: string`, `X,Y,Width,Height: double`, `Formula: Expr`, `Text,Unit,Mode,Variable: string`, `Surface: SurfaceSettings`, `Camera: CameraState`, `ImportedXml: string?` | 위치와 크기는 DIP, 원점은 용지 좌상단. 폭·높이 0은 뷰의 기본 크기. 종류는 Math/Note/Surface/Picture/Unsupported/Area. Text는 종류에 따라 메모·설명·PNG base64·진단이다. 원본 XML은 데이터로만 보관한다. |
| Area → 화면·인쇄·저장 | `Region.AreaId: Guid?`는 부모, `Collapsed: bool`은 해당 Area의 접힘 상태, `Text`는 제목, `Y, Height`는 펼친 문서의 시작과 세로 범위다. | Area를 쓰는 문서는 스키마 2로 저장한다. SMath의 중첩 region과 terminator로 경계를 복원한다. 스키마 1의 미지원 영역에 원본 XML이 있으면 열 때 복구한다. |
| Area → 입력·계산 | `AreaLayout.IsVisible(region)`, `DisplayY(logicalY)`, `LogicalY(displayY)` | 화면과 인쇄는 보이는 셀만 쓰고 접힌 공간을 줄인다. 클릭 좌표는 펼친 문서 좌표로 되돌린다. 계산기와 worker는 저장된 전체 영역과 정의 순서를 사용한다. [공유 검사](../checks/Worksheet.Checks/AreaChecks.cs) |
| 수식 입력 → 편집기 | `FormulaParser.ParseInteractive(string source) → Expr`, `Expr(Op: string, Text: string, Args: Expr[])` | 숫자는 원래 문자열, 단위는 카탈로그 ID, 변수는 이름이다. 리프는 number/name/unit/variable/hole, 단항은 neg/round/square/brace다. 이항은 +, -, *, /, skew, frac, ^, xor, :=다. 새 입력에서 기준선 ^는 xor, **는 거듭제곱 노드 ^를 만든다. 기존 .wmws에 저장된 ^ 노드는 거듭제곱으로 읽는다. 이름용 첨자는 name/variable의 Text에 보존한다. call의 Text는 함수 이름이며 Args 순서는 인자 순서다. 파서 오류는 영어 `MathError`다. |
| 슬롯 편집 → 공통 AST | `ExpressionEdit.At(root, path) → Expr`, `Bind(sheet, region, path, expression) → Expr`, `Replace(root, path, value) → Expr`. `path: ReadOnlySpan<int>` | 빈 경로는 루트, 각 정수는 바로 아래 Args의 0 기반 인덱스. 같은 스냅샷의 유효한 경로를 전달한다. 바인딩은 앞선 정의와 함수 매개변수를 우선하고 그 밖의 카탈로그 이름은 ID로 확정한다. 정의의 좌변과 명시적 `@unit`·`$variable`의 역할을 보존한다. |
| SMath → 문서·출력 | `Region.ImportDisplay: SMathDisplay?`, `ResultAction: string?`, `Precision, ExponentialThreshold: int?`, `TrailingZeros, SignificantDigits, ShowResult: bool`, `RequestedUnit, UnitWarning: string?`, `UnitExpression: Expr?` | 원식과 별도로 요청 단위와 표시 설정을 보존한다. ResultAction이 null이면 원본에 result 요소가 없다. 원본 XML 안의 결과는 참고값이다. 메타데이터가 없는 기존 .wmws는 기존 표시 방식을 쓴다. |
| 단위 입력 → 자동완성·표시 | `Catalog.Find(string prefix) → IEnumerable<Unit>`, `Unit(Id, Symbol, Name, Scale, Dim, Offset, Absolute, Constant, Aliases, InformationPower)` | ID·기호·이름·별칭은 string, 계수와 오프셋은 double, 두 플래그는 bool, 정보량 지수는 int. 표시에는 기호, 선택·저장에는 ID를 쓴다. 같은 기호의 여러 후보를 유지한다. |
| 편집기 → 계산기 | `Calculation.Run(Sheet sheet, CancellationToken token) → Dictionary<Guid, Answer>` | Y → X → Id 순으로 평가한다. Math의 `Mode`는 Numeric/Simplify/Expand/Factor/Differentiate, `Variable` 기본값은 x. `Unit=""`은 기본 단위. 취소는 호출자에게 예외로 전달된다. |
| 계산기 → 두 뷰 | `Answer(Display: string, Failed: bool, Value: Quantity?, Mesh: SurfaceMesh?, Warning: string?)` | 숫자 결과는 Display와 Value, 기호 결과는 Display, 표면은 Mesh. 함수 정의 성공 시 빈 Display가 가능하다. Note/Picture는 사전에 항목이 없다. 두 호스트는 `CellDisplay.For(region, answer)`에서 수식 옆의 결과와 셀 왼쪽 하단의 진단을 얻는다. 출력 단위만 실패했을 때는 남은 Value를 기본 단위로 표시한다. 작성자 설명 다음에 계산 오류와 출력 단위 경고를 표시하며 화면·인쇄에 같은 옅은 갈색 배경을 쓴다. 경고는 한 줄이며, 폭을 넘으면 말줄임표를 표시한다. 전체 문구는 툴팁과 웹의 편집 패널에서 읽는다. SMath의 미지원 수식에 붙은 설명은 원본 XML에서 복원한다. |
| 수치 엔진 → 표시 | `Quantity.Value: double`, `Dim: Dimension`, `Absolute: bool`, `InformationPower: int`, `Preferred: string?` | Value는 정규화한 유한값이다. Dim은 길이·질량·시간·전류·온도·물질량·광도의 일곱 int 지수다. 절대온도와 온도차를 구별한다. 두 호스트는 `Calculation.Display(value, region)`으로 단위와 표시 정밀도를 적용한다. |
| 표면 설정 → 샘플러 | `XMin,XMax,YMin,YMax: string`, `XUnit,YUnit,ZUnit: string`, `Samples: int`, `XDisplay,YDisplay,ZDisplay: string` | 범위는 앞선 정의를 쓸 수 있는 식이다. 기본 범위 −1…1, 기본 축 단위 "1", 기본 양축 각 65 샘플, 허용 2…256. 빈 표시 단위는 샘플 단위를 따른다. |
| 샘플러 → 뷰 | `SurfaceMesh.Vertices: IReadOnlyList<SurfacePoint>`, 점마다 `X,Y,Z: double`. `TriangleIndices: IReadOnlyList<int>` | 좌표는 각 축의 샘플 단위, 삼각형당 인덱스 3개. 그릴 수 없는 지점은 구멍으로 둔다. 표시 축 값은 `UnitDisplay.AxisValue(value, source, target)`로 계산한다. |
| 뷰 ↔ 문서 | `CameraState(Yaw,Pitch,Width,PanX,PanY)` 모두 double | 각도는 도, Width는 정규화한 장면의 직교 투영 폭, Pan은 카메라의 수평·수직 장면 단위. 초기값은 −45, 30, 3.8, 0, 0. 회전·줌·이동을 저장해 두 호스트에서 복원한다. |

## 3. 웹 편집기 모듈과 인터페이스

App은 문서와 실행 취소 기록을 소유한다. MathEditor는 수식과 선택한 슬롯의 변경을 전달한다. 공통 코어가 입력 명령과 페이지 배치를 처리하고, 웹 호스트가 DOM 이벤트·파일 핸들을 관리한다. [문서 편집](../src/web/Worksheet.Web/App.razor.cs) · [수식 편집](../src/web/Worksheet.Web/MathEditor.razor)

| 연결 | 입력 변수 | 출력·소유권과 실패 처리 |
|---|---|---|
| 용지 뷰 → 세션 | `clientX, clientY, paperLeft, paperTop, zoom: double`, `regionId: Guid?`, `path: int[]` | 확대된 용지의 현재 bounding rect(스크롤 반영)에서 `x=(clientX-paperLeft)/zoom`, `y=(clientY-paperTop)/zoom`. 줌 원점은 좌상단, zoom>0. 저장은 DIP, 이동 종료에만 변경 한 건으로 확정한다. |
| 키/IME → 세션 | `Typed(text: string, caret: int)`, `Key(key, text, start, end) → bool`, `path: int[]`, `FormulaChanged: EventCallback<Expr>` | IME가 조합을 마치면 입력을 해석하고, 이름을 바인딩한 뒤 선택한 슬롯을 교체한다. 불완전한 수식은 빈 슬롯을 표시하고 입력칸에는 작성 중인 원문과 오류를 유지한다. 후보 목록에서 Esc는 입력한 이름을 변수로 확정한다. |
| 세션 → 화면·실행 취소 | `sheet: Sheet`, `selectedId: Guid?`, `selectedPath: int[]`, `revision: long`, `undo, redo: 문서 스냅샷 스택` | 확정 편집은 undo 한 건, 새 편집은 redo 초기화. undo/redo·새 문서·미리보기마다 계산 세대를 갱신한다. 영역 삭제 시 사라진 선택과 결과를 버린다. 선택·줌·임시 입력은 .wmws에서 제외한다. |
| 세션 → 수식 뷰 | `region: Region`, `answer: Answer?`, `selectedPath: int[]` | 구조화된 HTML·CSS 및 높이가 늘어나는 SVG 괄호로 분수·지수·루트·괄호를 표시한다. 각 슬롯의 AST 경로를 클릭/키보드 선택 이벤트로 돌려준다. 단위 후보 확정은 ID, Esc로 확정한 변수는 이름으로 전달한다. 메모는 일반 텍스트로 렌더링한다. |
| 파일 선택 → 공통 디코더 | `name: string`, `size: long`, `input: Stream`, `token: CancellationToken` → `SheetFile.Read(Stream input, string extension): Sheet` | 선택한 브라우저 파일을 크기 제한 내에서 비동기 복사해 위치 0인 seekable 메모리 스트림을 전달한다. .wmws는 64,000,000바이트, .sm/.smz는 32 MiB. 확장자·실제 읽은 바이트·압축 해제 한도를 검사한다. 검증이 끝나야 새 문서로 전환한다. 오류·취소 시 현재 문서는 유지한다. |
| 공통 인코더 → 파일 저장 | `SheetFile.Write(Sheet sheet, Stream output): void`, `fileName: string`, `bytes: Uint8Array` | 입력/출력 스트림의 수명은 호출자가 관리한다. 검증 후 UTF-8 JSON을 쓴다. WPF의 기존 `Read(path)`와 `Save(sheet,path)`는 이를 감싸며 임시 파일 교체를 유지한다. 웹은 Blob URL로 .wmws를 내려받고 사용 후 해제한다. WASM Release 트리밍에서 동작하도록 JSON 타입 메타데이터를 생성하고 왕복 검사한다. |
| 세션 ↔ 표면 뷰 | `regionId: Guid`, `mesh: SurfaceMesh`, `surface: SurfaceSettings`, `camera: CameraState`, `widthCssPx,heightCssPx,devicePixelRatio: double` | WebGL은 픽셀 버퍼 크기에만 기기 배율을 적용한다. 축·눈금과 시점을 WPF와 맞춘다. 제스처 완료 시 변경된 camera와 Id를 반환한다. 카메라 변경은 기존 mesh를 다시 그린다. |
| 뷰 → 공통 페이지 배치 → 인쇄 | `sheet.Page`, `regions: (id,x,y,measuredWidth,measuredHeight)[]` 전부 DIP(키는 Guid), 고정된 `answers`와 카메라 | 공통 출력은 `IReadOnlyList<PrintPlacement>`이며 각 항목은 Id, 0부터 시작하는 Page, Left, Top, Scale을 갖는다. WPF의 같은 Y 행 묶기·가로 맞춤·행 단위 페이지 나눔을 공유한다. 웹은 확정된 배치와 그래프 스냅샷을 인쇄 DOM에 그린 뒤 브라우저 인쇄를 연다. |

표면·데이터 그래프·행렬·고급 수치 계산이 있거나 영역 수가 32개 이상이면 Web Worker에서 같은 계산 엔진을 실행한다. 작은 문서와 worker를 시작할 수 없는 브라우저는 UI의 WASM 런타임에서 계산한다. 아래 메시지는 같은 탭 내부에서 전달한다. [WorkerCalculator](../src/web/Worksheet.Web/WorkerCalculator.cs) · [메시지 처리](../src/web/Worksheet.Web/wwwroot/workerEngine.js)

| 방향 | 변수와 전송 형식 | 처리 규칙 |
|---|---|---|
| UI → worker | `kind: "calculate"`, `documentId: string`(GUID), `revision: number`(안전한 정수), `sheetJson: string`(공통 스키마의 스냅샷) | UI가 요청 번호를 증가시킨다. 밀린 작업은 최신 스냅샷 하나만 예약한다. 실행 중인 동기 WASM이 메시지를 받을 수 없을 때는 worker를 종료·교체해서 중단한다. |
| worker → UI | `kind: "result"`, 현재 documentId·revision, `json: string` | worker가 생성한 JSON 문자열을 그대로 전달하고 UI가 같은 형식 정보로 한 번 읽는다. 행은 id, display, failed, warning, value, mesh, plot, matrix, primitive를 가진다. plot의 X·Y와 선택적인 Z·Color는 숫자 배열이고 units는 문자열 배열이다. mesh는 XYZ 정점과 0 기반 삼각형 인덱스를 가진다. |
| worker → UI | `kind: "error"`, 같은 식별자, `message: string` | 전달이나 역직렬화가 실패하면 현재 요청만 같은 탭에서 로컬 재계산한다. 복구할 수 없는 오류는 셀에 표시한다. 식 하나의 오류는 해당 행의 failed/display로 전달한다. 현재 문서·세대가 일치하는 응답만 적용해 이전 계산이나 취소된 결과가 최근 편집을 덮지 못하게 한다. |

0.3.5의 `WorkerValue`에서 `powers: int[7]`는 SI 차원 지수의 분자, `informationPower: int`는 정보 단위 지수의 분자다. 하나라도 분수이면 `denominators: int[8]`에 같은 순서로 양의 분모 7개와 정보 단위의 분모를 보낸다. 생략하면 모든 분모는 1이다. .wmws는 원래의 수식과 표시 단위를 저장하고 열 때 재계산한다.

## 4. 구현 순서와 인수 기준

단일 식 데모에 이어 편집기, 표면, 인쇄를 포함한 계산지를 배포했다. main의 웹 워크플로가 브라우저 검사를 마치면 같은 빌드의 wwwroot를 게시하고 공개 URL에서 다시 검사한다. [웹 워크플로](../.github/workflows/web.yml)

| 단계 | 산출물 | 해당 단계의 완료 기준 |
|---|---|---|
| 0 · 기반 | 디렉터리·프로젝트 참조 분리, 공통 슬롯 편집 API, 브라우저 단일 식 화면, 두 CI | 소스 ZIP 구조로 Windows 솔루션 빌드. 브라우저에서 저장소 하위 경로로 부팅하고 통신을 차단한 채 1 → 0.5 MPa, 잘못된 차원·구문 진단과 복구를 검사한다. |
| 1 · 문서 호환 | 공통 스트림 I/O, 브라우저 로컬 열기·저장, .wmws 및 .sm/.smz 읽기 | 기존 WPF .wmws → 웹 → WPF와 반대 방향을 검사한다. ID·정의 순서·한글·표면 설정·카메라·원본 미지원 XML을 보존한다. 잘못된 버전·손상·크기 초과 입력은 열려 있던 문서를 바꾸지 않는다. |
| 2a · 편집 1순위 (#22–23, WPF 공동) | 정의와 참조를 입력할 최소 다중 영역, 입력키가 표시되는 세 첨자 메뉴와 동일한 키 명령, 기준선 XOR, 선언 변수의 갈색 이탤릭과 키보드 자동완성 | 실제 키 입력으로 e²를 만들고, 여러 글자·아래첨자 변수의 후보를 ↑/↓와 Tab/Enter로 확정한다. 메뉴로 위·아래 이름 칸을 삽입하고 두 칸이 비어도 선언할 수 있는지 확인한다. 선택한 변수의 제곱·세제곱과 단위, `5^3`의 결과 6과 [비트 연산 표시](../DETAILED_IMPLEMENTATION_SPEC.md#bit-operation)를 검사한다. [공통 인수 기준](../DETAILED_IMPLEMENTATION_SPEC.md#scripted-variables) |
| 2b · 스크래치패드 편집 | [Insert의 괄호·분수 3종과 가변 분수선](../DETAILED_IMPLEMENTATION_SPEC.md#brackets-and-fractions), 영역 배치, 수식 슬롯, 메모, 자동완성, 단축키, undo/redo, 영어 UI, 재계산 예약 | 두 앱에서 Pressure.sm을 열어 면적 20 → 40 → 실행 취소한다. 압력은 1 → 0.5 → 1 MPa, 40일 때 보조 결과는 (500/m²) · kN. 이름 충돌·함수·기호 모드·오류 전파·IME도 같은 사례로 검사한다. |
| 3 · 3D와 응답성 | 로컬 worker, 표면 렌더링, 회전·이동·줌·축 단위 | 같은 65×65 격자에서 삼각형 8,192개와 중심 높이를 비교한다. 편집 중 이전 계산이 늦게 끝나도 최신 결과와 시점만 표시한다. |
| 4 · 인쇄와 정식 배포 | 페이지 배치 공통화, 브라우저 인쇄/PDF | WPF와 웹에서 두 페이지의 수식·메모·표면 경계를 비교한다. 브라우저 검사를 통과한 wwwroot를 Pages 아티팩트로 배포하고, Windows 인수 검사 결과도 같은 버전으로 기록한다. 저장소 경로 아래에서 _framework 자산까지 로드되는지, 편집·열기·저장 중 데이터 요청이 없는지 확인한다. |
| 5 · 고급 계산 | 실수 방정식·최적화·ODE, 적분·미분, 데이터 그래프 및 행렬 | 두 호스트의 Insert, 편집·저장·재계산과 출력의 검사 사례는 0.3.0 사용자 매뉴얼과 진행표에서 확인한다. 라플라스·푸리에 변환은 후속 개발 대상이다. |

공통 프로젝트가 바뀌면 [Windows 인수 검사](../.github/workflows/windows.yml)와 [웹 인수 검사](../.github/workflows/web.yml)가 모두 실행된다. 저장 형식을 확장할 때는 두 호스트에서 이전 버전 파일을 여는 예제를 함께 추가한다. 동작이 바뀌는 기능은 [진행표](../PROGRESS.md)에 호스트별 상태와 확인한 예제를 기록한다. 배포 버전은 검증한 동일 커밋으로 추적한다.

## 0.3.0 공통 계약

- 수식의 `call` 노드는 `Text`에 함수명, `Args`에 순서가 있는 부분식을 보관한다. `AdvancedEvaluation.Locals(call, childIndex)`가 식의 로컬 기호를 정의한다. 적분의 경계, solver 추정값과 ODE 초기 상태는 바깥 계산지의 값을 사용한다. `piecewise`는 처음으로 참인 조건의 식만 계산한다.
- `Region.ShowSubstitution`, `ResultFormat` 및 `Digits`는 셀별 설정이다. 예전 문서를 읽을 때 기본값은 각각 false, General, 6이다. `Answer.Value`는 표시하기 전의 스칼라이고, 배열은 `MatrixValue(Rows,Columns,Cells)`에 행 우선으로 보관한다. 확정된 부정적분은 `Answer.Primitive`에 수식 트리를 넣어 양쪽 화면에서 수식으로 그린다.
- `Region.Kind="DataPlot"`의 `Plot`에 Source, Table, X, Y, Z, Color, Minimum, Maximum, Samples, Style, Palette를 저장한다. 결과 X/Y 및 선택적인 Z/Color는 같은 길이의 배열이다. 축별 단위와 시점까지 인쇄에 반영한다. 행렬·계산 결과·그래프 점은 저장 파일을 열 때 다시 구한다.

## 0.3.1 예제 계산지

두 호스트는 `WorksheetExamples.All`의 순서와 `WorksheetExample.Title`로 Examples 메뉴를 구성한다. `WorksheetExample.FileName`은 공통 어셈블리에 포함된 원본을 식별한다. `WorksheetExamples.Open(example)`은 그 파일을 읽어 문서와 셀에 새 ID를 부여하고 영역 소속 관계를 보존한 `Sheet`를 반환한다. 두 호스트 모두 일반 파일과 같은 경로로 표시·재계산하며, 브라우저는 앱을 연 뒤 네트워크를 끊어도 모든 예제를 열 수 있다.

## 0.3.2 단일 방정식 표시

숫자 모드에서 셀 전체가 내장 `solve`, `newton`, `bracket` 호출이면 두 호스트는 `SolverNotation.For(region, sheet)`의 방법명과 잔차식 여부로 입력 열을 그린다. 식과 설정의 클릭 경로는 원래 `Args` 인덱스를 사용한다. 성공한 해는 **Solution** 열의 `Answer.Display`에 표시하며, 복수 실근의 전체 수치 벡터는 `Answer.Matrix`에 보관한다.

계산 worker와 이를 호출하는 스크립트는 내용이 바뀌면 파일명도 바뀐다. 확대율(25–400%)과 사이드바 폭은 화면 상태로 관리하며, 포인터 위치는 계산지 좌표로 환산한다. **Return to default layout**은 기본 폭과 100%를 복원한다.
