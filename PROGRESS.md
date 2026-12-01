# 공학 계산지 개발 진행표

마지막 갱신 · 2026-12-01

**0.3.5 웹·Windows 계산지.** 단위가 붙은 값에 `**(3/2)` 같은 유리수 지수를 사용할 수 있다. 공통 검사 38/38, Windows 편집·인쇄 및 공개 Pages에서 초기 로딩 후 네트워크를 끊은 Chrome 검사를 통과했다. [웹 계산지](https://hwlee03a.github.io/wysiwyg-calculation-pad/) · [Windows 앱 ZIP](https://github.com/hwlee03a/wysiwyg-calculation-pad/actions/runs/46752537608/artifacts/15543691039) · [영문 매뉴얼](docs/USER_MANUAL.en.md) · [한국어 매뉴얼](docs/USER_MANUAL.ko.md)

**남은 현장 인수**는 회사 PC에서 SDK·프린터 사용 가능 여부를 확인하고, 실제 사용하는 SMath 계산지와 SMath 기준 결과를 대조하는 것이다. 한글 IME 조합과 편집·그래프 제스처의 사용감도 실제 입력 장치로 확인할 항목이다.

## 웹 버전과 WPF 공동 유지보수

| 번호 | 작업 | WPF | 웹 | 확인한 범위와 다음 기준 |
|---|---|---|---|---|
| 35 | 단위가 있는 값의 분수 거듭제곱과 결과 단위 환산 | [Windows 화면·인쇄 통과](https://github.com/hwlee03a/wysiwyg-calculation-pad/actions/runs/46752537608) | [공개 Pages 오프라인 검사 통과](https://github.com/hwlee03a/wysiwyg-calculation-pad/actions/runs/46752537597) | (4 m²)^(3/2) = 8 m³, (4 m)^(3/2) = 8000 cm^(3/2). 직사각형 이중적분을 길이 단위와 원래의 3/2 지수로 계산한다. |
| [16](#integration-16) | 부정적분·정적분 | [Windows 실행 검사 통과](https://github.com/hwlee03a/wysiwyg-calculation-pad/actions/runs/46693213457) | [공개 Pages 오프라인 검사 통과](https://github.com/hwlee03a/wysiwyg-calculation-pad/actions/runs/46693213594) | 적분상수, 유한 구간의 세 계산 방법, 치환·부분적분, 분모의 극점 처리를 확인한다. |
| 34 | 그래프 복원·진동 예제, 사이드바 폭·확대율 조절 | [실행·화면 조절·인쇄 통과](https://github.com/hwlee03a/wysiwyg-calculation-pad/actions/runs/46676559650) | [오프라인·공개 Pages 검사 통과](https://github.com/hwlee03a/wysiwyg-calculation-pad/actions/runs/46676560042) | 세 예제의 XY·XYZ 곡선, 혼합 버전 재현, 로컬 복구, 쉼표 위치, 사용자 지정 배율과 기본값 복원을 검사한다. |
| 33 | 방정식과 해를 분리한 Solver 표시 | [Windows 실행·인쇄 검사 통과](https://github.com/hwlee03a/wysiwyg-calculation-pad/actions/runs/46672757199) | [공개 Pages 오프라인 Chrome 검사 통과](https://github.com/hwlee03a/wysiwyg-calculation-pad/actions/runs/46672757252) | 입력 수식과 해 사이에 여백과 화살표를 두고, 미지수·초깃값·구간을 따로 편집한다. |
| 32 | 주제별 예제 계산지와 Examples 메뉴 | [Windows 메뉴·계산·그래프·인쇄 검사 통과](https://github.com/hwlee03a/wysiwyg-calculation-pad/actions/runs/46669000451) | [공개 Pages에서 오프라인 검사 통과](https://github.com/hwlee03a/wysiwyg-calculation-pad/actions/runs/46669000379) | 압력, 단위 환산, 방정식, 미적분, 구간별 함수, 행렬·그래프, 진동을 편집 가능한 예제로 연다. |
| 14–15, 29 | 방정식·최적화·미분방정식, 구간별 함수, 대입·서식, 행렬·CSV 및 XY/XYZ 그래프 | [편집·계산·인쇄·패키지 통과](https://github.com/hwlee03a/wysiwyg-calculation-pad/actions/runs/46665513204) | [로컬 계산·배포·공개 주소 검사 통과](https://github.com/hwlee03a/wysiwyg-calculation-pad/actions/runs/46665513098) | 4차 다항식의 실근, Excel 붙여넣기, 색상축을 가진 3D 데이터를 포함한다. [검증한 소스](https://github.com/hwlee03a/wysiwyg-calculation-pad/commit/f509c79e1fc9f31cbb47dc8054cb38676e0f6637) |
| 31 | SMath Area 가져오기·생성·접기/펼치기 | [Windows 편집·인쇄 통과](https://github.com/hwlee03a/wysiwyg-calculation-pad/actions/runs/46658024749) | [공개 Pages 검사 통과](https://github.com/hwlee03a/wysiwyg-calculation-pad/actions/runs/46658024611) | 내부 셀을 계속 계산하고 보이는 영역만 인쇄한다. 중첩, 아래 셀 위치 복원, 접힘 상태 저장 및 이전 파일의 원본 XML 복구를 확인했다. |
| 30 | 셀 왼쪽 아래에 경고 표시 | [Windows 화면·인쇄 검사 통과](https://github.com/hwlee03a/wysiwyg-calculation-pad/actions/runs/46658024749) | [배포·공개 주소 검사 통과](https://github.com/hwlee03a/wysiwyg-calculation-pad/actions/runs/46658024611) | 매우 옅은 갈색 셀의 설명 아래에 경고를 한 줄로 표시한다. 생략된 문구는 툴팁에서 확인한다. 결과 단위만 잘못된 경우 계산값을 기본 단위로 보여주며 다시 클릭해 고칠 수 있다. |
| 28 | 연·월·주와 단위 입력 별칭 | [Windows 편집·인쇄 검사 통과](https://github.com/hwlee03a/wysiwyg-calculation-pad/actions/runs/46649541770) | [배포·공개 주소 검사 통과](https://github.com/hwlee03a/wysiwyg-calculation-pad/actions/runs/46649541875) | 공통 검사 22/22 통과. 수식·결과 단위·자동완성에서 시간과 공학 단위 별칭을 처리한다. [단위표와 환산 기준](ENGINEERING_UNITS.md) |
| 27 | SMath의 암묵적 단항 괄호와 결과 단위 | [Windows 편집·인쇄 검사 통과](https://github.com/hwlee03a/wysiwyg-calculation-pad/actions/runs/46645496523) | 원본 재현 및 [공개 주소 검사 통과](https://github.com/hwlee03a/wysiwyg-calculation-pad/actions/runs/46645496517) | 본문과 출력 단위의 괄호 처리, 단위 오류 분리, 표시·왕복 검증. [호환성 계획](docs/SMATH_IMPORT_PLAN.md) |
| 26 | 빈 용지 커서 방향키 이동 · 용지에서 결과 단위 편집 | 기존 결과 단위 편집 | [공개 주소 검사 통과](https://github.com/hwlee03a/wysiwyg-calculation-pad/actions/runs/46642972652) | 방향키 네 개로 위치를 옮긴 뒤 수식을 입력한다. 계산 결과를 선택해 단위를 바꾸고 저장·복원한다. |
| 25 | 용지에 직접 수식 입력 · 방향별 다중 선택 | 기존 단일 셀 편집 | [공개 주소 검사 통과](https://github.com/hwlee03a/wysiwyg-calculation-pad/actions/runs/46640173454/attempts/2) | 빨간 삽입 커서, Enter로 다음 수식 입력, Ctrl+클릭 선택 전환, 왼쪽 교차·오른쪽 포함 선택, 그룹 이동 및 실행 취소 |
| 19 | 공통 코어와 호스트 분리 | 새 경로에서 Release 빌드 | 공통 엔진에서 다중 영역 계산 · 브라우저 검사 통과 | 두 앱이 같은 코어·단위표·수식 편집 규칙을 참조한다. 공통 검사 16/16 통과. Windows에서 편집·파일·인쇄를, 브라우저에서는 통신을 차단한 상태로 같은 계산 규칙을 확인했다. [Windows 검사](https://github.com/hwlee03a/wysiwyg-calculation-pad/actions/runs/46635305985) · [웹 검사](https://github.com/hwlee03a/wysiwyg-calculation-pad/actions/runs/46635771909) |
| 22 | **수식 편집 1순위** · 첨자 3종 삽입·선언 변수 | 구현 · Windows 검사 통과 | 구현 · 브라우저 검사 통과 | 키 안내가 있는 메뉴 또는 키보드로 거듭제곱·이름용 아래첨자·이름용 위아래첨자(양쪽 공란 허용)를 삽입한다. 여러 글자·아래첨자 변수의 갈색 이탤릭과 ↑/↓·Tab/Enter 자동완성, 변수의 제곱·세제곱을 확인한다. [공통 인수 기준](DETAILED_IMPLEMENTATION_SPEC.md#scripted-variables) |
| 23 | **수식 편집 1순위** · 기준선 XOR와 비트 연산 표시 | 구현 · Windows 검사 통과 | 구현 · 브라우저 검사 통과 | 5³ = 125, `5^3` = 6. 비트 연산을 포함한 식에 왼쪽 위 `BIT_OPERATION` 태그·필수 테두리·옅은 노란 내부 배경을 표시한다. [공통 인수 기준](DETAILED_IMPLEMENTATION_SPEC.md#bit-operation) |
| 24 | Insert의 괄호·분수 및 가변 분수선 | 구현 · Windows 검사 통과 | 구현 · 브라우저 검사 통과 | 소·대·중괄호 및 좌/우형·사선형·상하형 분수를 선택한다. 상하형 분수선의 너비는 긴 분자·분모에 맞추고 괄호 높이는 중첩된 내용의 높이에 맞춘다. [공통 인수 기준](DETAILED_IMPLEMENTATION_SPEC.md#brackets-and-fractions) |
| 20 | 문서 호환과 웹 스크래치패드 | 구현 · 파일 왕복 검사 통과 | 구현 · 로컬 파일 왕복 검사 통과 | 다중 영역, 위치 기반 재계산, SMath 압력 예제 편집, 실행 취소와 .wmws 재열기를 검사한다. |
| 21 | 표면·인쇄·GitHub Pages | 구현 · Windows PDF 검사 통과 | [웹 계산지](https://hwlee03a.github.io/wysiwyg-calculation-pad/) · 표면·페이지 인쇄 구현 | main의 브라우저 검사를 통과한 정적 파일을 Pages에 배포한다. 삼각형 8,192개의 표면·카메라 저장을 확인했다. 두 호스트에서 한글 메모와 그래프를 포함한 두 페이지 PDF를 검사했다. |

[웹 구현 계획과 변수별 인터페이스](docs/WEB_IMPLEMENTATION_PLAN.md) · [Windows 검사](.github/workflows/windows.yml) · [브라우저 검사](.github/workflows/web.yml)

## 첫 버전 진행표

| 번호 | 사용자가 요청한 기능 또는 구현 작업 | 상태 | 확인한 내용 또는 완료 판정 기준 |
|---|---|---|---|
| 01 | 회사 PC에서 소스만 받아 명령줄로 빌드 | 구현 · 회사 PC 확인 대기 | Windows 실행기에서 설치된 SDK 팩과 빈 패키지 캐시로 복원·빌드하고 앱 창을 열었다. 회사 PC는 현장 인수 대상이다. |
| 02 | 물리량의 차원 계산 | 검증 완료 | 압력 ÷ 힘은 면적의 역수이며 압력 × 면적은 힘이다. 일곱 기본 차원과 지수 범위도 검사했다. [구현](src/shared/Worksheet.Core/Units/Dimension.cs) |
| 03 | 공학 단위 환산과 결과 단위 자동 보완 | 구현 · 검사 통과 | 압력과 면적으로 힘을 재계산하고 출력 단위로 kN을 고르면 압력에 역면적을 보완한다. 262개 단위·상수 항목과 복합 단위식, 절대온도·온도차를 지원한다. |
| 04 | 단위·상수 자동완성과 변수 구분 | 구현 · 키 입력 검사 통과 | WPF 입력칸에서 m → ↓ → Tab으로 mm를 고르고 Esc로 변수 m을 확정했다. 카탈로그 기호는 굵은 파란색으로 그린다. |
| 05 | 자유 배치 계산지와 WYSIWYG 수식 편집 | 구현 · 주요 경로 검증 | 자유 배치, 메모, 구조식 슬롯 편집, 두 분수 표기·지수·루트·로그·괄호, 복사·붙여넣기와 실행 취소를 제공한다. Windows에서 계산지 피연산자의 직접 수정·취소와 한글 메모를 검사했다. |
| 06 | 변수·함수 정의, 수치 계산과 자동 재계산 | 구현 · 검사 통과 | 위치별 바인딩, 함수 정의 시점의 환경, 편집 중 재계산, 이전 계산 취소와 실패 전파를 구현했다. 재정의와 앞선 정의 오류를 검사했다. |
| 07 | 기본 기호 계산 | 구현 · 검사 통과 | 유리수 계수의 다항식 단순화·전개·공통인수/제곱차 인수분해와 사용자 함수 미분을 검사했다. x/x의 정의역을 보존한다. |
| 08 | 3D 표면 데이터 생성 | 검증 완료 | 65×65개 지점에서 방향이 일관된 삼각형 8,192개를 생성했다. 값이 없는 지점, 잘못된 입력과 취소도 검사했다. [구현](src/shared/Worksheet.Core/Graphing/SurfaceMeshBuilder.cs) |
| 09 | 워크시트에서 3D 그래프 회전·줌·이동 | 구현 · 표면과 출력 검증 | 표면의 회전·줌·이동, 축 단위, 시점 저장을 연결했다. 함수 변경에 따른 중심 압력 2→3 MPa, 시점 왕복, 회전된 표면의 PDF 출력을 검사했다. |
| 10 | **SMath Studio 계산지 열기** | 구현 · 실사용 파일 확인 대기 | SMath XML과 12비트 LZW 압축을 읽는다. 같은 압력 예제의 일반·압축 문서에서 1→0.5 MPa 재계산을 검사했다. 미지원 영역에는 사유를 표시하고 원본 XML을 보존한다. |
| 11 | 자체 계산지 저장·재열기 | 구현 · 왕복 검사 통과 | 버전 있는 .wmws에 수식 트리·선택 단위·위치·한글·그래프·카메라·용지를 저장한다. 같은 디렉터리에서 임시 파일을 완성한 뒤 교체하고, 다시 열 때 값을 재계산한다. |
| 12 | PDF 출력 | 구현 · Windows PDF 검사 통과 | 페이지 미리보기와 Windows 인쇄를 연결했다. 실제 두 페이지 PDF의 한글·영문 메모, 로그, 표면 픽셀과 콘텐츠 경계를 검사했다. |
| 18 | 영어 사용자 인터페이스 | 구현 · Windows 실행 확인 | 메뉴·편집 도구·카탈로그 설명·계산 진단·도움말을 영어로 제공한다. Windows에서 앱 명령과 한글 메모 입력·출력을 검사했다. |

### 확인한 SMath 파일

| 파일 | 대조한 결과 |
|---|---|
| [Pressure.sm](examples/Pressure.sm) | 프로젝트의 압력 예제. Windows에서 면적의 숫자를 20에서 40으로 직접 고쳐 0.5 MPa를 확인하고 실행 취소로 1 MPa를 복원했다. |
| [fluid_weight.sm](https://github.com/denisgomes/psi/blob/840f24f0c93f847ae0ff411322bf38c26731ad05/calcs/fluid_weight.sm) | SMath Desktop 0.99.7610.506의 16개 영역을 읽었다. 원본 출력 단위로 내경 10.02 in, 단면적 78.8543 in², 유체 하중 341.597 lbf를 재계산했다. |
| [matrix_S_T_RT_SS_PP.smz](https://github.com/3dformortals/3dformortals.github.io/blob/85e7c7a12c48c03bdf4a85333ab246515fa627af/formalldistort/download/matrix_S_T_RT_SS_PP.smz) | SMath Studio 0.93의 실제 LZW 압축 문서에서 두 영역을 복원했다. 스칼라 식은 4.27037×10⁻⁶, 행렬 식은 미지원 진단을 표시했다. |
| [GravitationAcceleration.sm](https://github.com/fcocarrascob/SMathpy/blob/main/examples/GravitationAcceleration.sm) | 13개 영역의 일반 파일에서 메모와 내장 그림을 읽고, 문자열·행렬 연산 및 영향받은 계산을 미계산으로 표시했다. |

<a id="integration-16"></a>

## 16번 · 부정적분과 정적분 — 구현 완료

0.3.0부터 웹·Windows에서 **Insert → Integral**로 적분 기호를 넣고 `d(?)`에 적분 변수를 입력한다. **Insert → Integral settings**에서 아래 방법을 선택한다. [미적분 예제 계산지](examples/Calculus.wmws) · [입력 예제와 결과](docs/USER_MANUAL.ko.md#범위방정식적분-입력-예제)

| 방법 | 입력과 결과 |
|---|---|
| Indefinite | 식과 변수만 입력한다. 지원하는 원시함수를 찾아 **+ C**와 함께 표시한다. 예를 들어 ∫ dx/√(1+x²) = asinh(x) + C이다. |
| Analytic | 식·변수·하한·상한을 입력한다. 지원하는 원시함수로 계산하고, 적용할 수 없는 식이나 구간이면 이유를 표시한다. 예를 들어 ∫₀¹ x² dx는 **1/3**이다. |
| Numerical quadrature | 유한 구간에서 적응형 Gauss–Kronrod 방법으로 근삿값을 구한다. |
| Automatic | 해석 계산을 먼저 시도하고, 적용할 수 없으면 수치 적분을 시도한다. 예를 들어 ∫₀¹ exp(−x²) dx ≈ **0.746824**이다. |

0.3.4에서 양의 무차원 상수 a에 대한 1/√(a²+u²), 1/(u²−a²), 1/(a²−u²)의 치환적분과 다항식(최대 12차) × ln(m·x+b)의 부분적분을 추가했다. 정적분은 구간 전체에서 피적분식이 유한해야 한다. 분모를 무차원 변수의 4차 이하 다항식으로 인식하면, 구간 안에 서로 가까운 두 근이 있어도 검출한다. 무한 구간·이상적분은 지원 범위 밖이며, 부정적분은 등록된 규칙으로 풀 수 있는 식을 다룬다. [공통 적분 검사](checks/Worksheet.Checks/CalculusChecks.cs) · [원시함수·구간 검사](checks/Worksheet.Checks/WorksheetCalculusTableChecks.cs)

**이중정적분.** 0.3.4 웹 빌드를 Chromium에서 연 뒤 네트워크를 끄고 중첩 적분을 입력했다. 삼각형 0 ≤ y ≤ x ≤ 1에서 `integral(integral(x+y,y,0,x),x,0,1)`은 **0.5**이며, 순서를 바꾼 `integral(integral(x+y,x,y,1),y,0,1)`도 **0.5**이다. 두 단계 모두 수치 적분 또는 안쪽 해석·바깥 수치 적분으로도 같은 값을 얻었다. 두 단계 모두 `exactint`로 지정하면 이 예제에서 바깥 적분의 원시함수 미지원 진단이 표시된다.

**직사각형 영역의 이중정적분 예제.** 0.3.5부터 길이에 m를 붙이고 원래의 `**(3/2)` 식을 그대로 입력할 수 있다. `dn/(4*π)*quad(quad(1/(u**2+v**2+ell**2)**(3/2),v,v1,v2),u,u1,u2)`를 사용한다. 0.3.4에서는 같은 단위 입력에 `sqrt(...)**3` 표기가 필요했다.

| 적분 구간과 매개변수 | 계산지의 수치 결과 | 해석식 대조 |
|---|---|---|
| u, v 각각 0~1 m, ell = dn = 1 m | ≈ 0.0416667 | 1/24 |
| u는 −1~2 m, v는 −2~1 m, ell = 1.5 m, dn = −0.75 m | ≈ −0.0766667 | −0.07666674658318 |

두 경우 모두 0.3.5에서 `**(3/2)`를 그대로 썼으며, `integral`(자동)과 `quad`(수치)로 같은 결과를 확인했다. 중첩 `exactint`는 이 식에서 미지원 진단을 낸다. ell ≠ 0이면 `a := abs(ell)`, `F(u,v) := atan(u*v/(a*sqrt(u**2+v**2+a**2)))`를 정의해 `dn/(4*π*a)*(F(u2,v2)-F(u1,v2)-F(u2,v1)+F(u1,v1))`로도 직접 계산할 수 있다.

같은 피적분식의 **부정적분**도 0.3.4 웹에서 확인했다. `ell := 1`에서 `primitive(1/(u**2+v**2+ell**2)**(3/2),v)`와 그 식을 다시 u로 적분한 중첩 입력이 모두 `No supported analytic primitive for this integrand.`를 반환했다. 분모를 `sqrt(...)**3`으로 바꾸어도 같았다. 수학적으로 a = |ell| > 0, R = √(u²+v²+a²)일 때 첫 원시함수의 한 가지는 v/((u²+a²)R)이고, 두 번째는 atan(uv/(aR))/a이다. 차례로 미분해 원래 피적분식과 일치함을 확인했다.

**이중 부정적분 · 중첩 계산 미지원(0.3.4).** 오프라인 Chromium에서 `primitive(primitive(x,x),x)`와 `primitive(primitive(x*y,x),y)`는 적분 기호 두 개를 표시한 뒤 원시함수 미지원 진단을 냈다. 혼합 적분의 순서를 뒤집어도 같았다. `primitive(primitive(x,x),y)`는 오류 없이 안쪽 ∫를 결과에 남겼다. 재현과 수학적 기대값은 다음과 같다.

| 입력 | 기대하는 일반형 | 현재 결과 |
|---|---|---|
| `primitive(primitive(x,x),x)` | x³/6 + C₁x + C₂ | `No supported analytic primitive for this integrand.` |
| `primitive(primitive(x*y,x),y)` | x²y²/4 + F(x) + G(y) | 같은 진단 |
| `primitive(primitive(x,x),y)` | x²y/2 + F(x) + G(y) | (∫ x dx)·y + C |

같은 변수 적분을 두 셀로 나눌 때는 첫 셀에 `primitive(x,x)`, 다음 셀에 `primitive(x**2/2+C1,x)`를 직접 입력하면 x³/6 + C₁x + C와 동치인 결과가 나온다. 서로 다른 변수로 적분할 때 첫 적분의 상수는 다른 변수의 임의함수일 수 있다.

## 후속 기능과 검토 요청

| 번호 | 항목 | 현재 결정 |
|---|---|---|
| 13 | SMath `.sm`·Mathcad Prime `.mcdx`로 내보내기 | 검토 후보. 형식별로 대상 프로그램에서 열고 고쳐 재계산하는 시험이 필요하다. #10은 별도로 확정된 읽기 요구다. |
| 14 | 범위 변수·XY/XYZ 그래프, 벡터·행렬·CSV, 수치 근·미분, 결과 서식 | 웹·WPF 구현. 범위와 단위, 근의 잔차, 미분의 차원, 수치 서식의 왕복을 공통 검사에서 확인했다. 점·선 및 색상축은 [데이터 그래프 검사](checks/Worksheet.Checks/DataPlotChecks.cs)에서 확인한다. |
| 15 | 대입 과정, 구간별 함수, 고급 계산·문서·외부 연동 | 웹·WPF에 대입 과정, 구간별 함수, 실수 방정식, 다변수 연립방정식, 제약 국소 최적화, 초기값 ODE를 구현했다. 문서 템플릿·계산지 참조·외부 프로그램 연동은 후속이다. [공통 입력 시험](checks/Worksheet.Checks/AdvancedWorksheetChecks.cs) |
| 17 | 라플라스 변환·푸리에 변환 | 스크래치패드 완성 후 구현. 계산지에 입력한 함수의 라플라스 변환 또는 푸리에 변환을 구한다. |
| 29 | Excel·CSV 행렬 입력과 연산 | 두 앱의 오른쪽 격자에 표를 붙여넣고 행렬의 크기를 바꾼다. 겹치는 셀을 보존하고 새 셀은 0으로 채운다. 행렬·벡터 곱, 전치·내적, 단위를 검사했다. [행렬 검사](checks/Worksheet.Checks/MatrixChecks.cs) |

## 갱신 방법

- 새 기능 요청은 받은 날에 번호, 범위(v1 필수·후속·미정), 기대 동작을 기록한다. 이미 있는 요청을 구체화하면 기존 번호에 반영한다.
- 구현을 시작하면 상태를 **진행 중**, 일부만 작동하면 **일부 구현**, 코드가 준비되어 검사를 기다리면 **검증 대기**로 둔다. 합격 기준을 확인한 범위만 **검증 완료**로 바꾸고 날짜와 근거를 남긴다.
- 필요한 파일·환경이 없어 진행이 막히면 해당 행에 사유와 재개 조건을 기록한다. 요청·범위·상태가 바뀔 때 마지막 갱신일과 아래 이력을 함께 갱신한다.

## 변경 이력

| 날짜 | 관련 번호 | 변경 내용과 근거 |
|---|---|---|
| 2026-11-28 | 01–09, 11–12 | 공학 단위, 수식 편집, 함수·기호 계산, 3D·PDF를 포함하는 C#·WPF 첫 버전 범위를 정했다. [구현 계획](WPF_IMPLEMENTATION_PLAN.md) |
| 2026-11-29 | 01–03, 08–09 | 두 모듈을 시험 구현했다. 진행표 작성 시 소스를 새 폴더에 복사하고 빈 로컬 피드와 새 캐시에서 Release 빌드를 재확인했다. 경고·오류 0개, 검사 7/7 통과. [검사 코드](checks/Worksheet.Checks/Program.cs) |
| 2026-11-29 | 10, 13 | SMath 일반·압축 파일 읽기를 v1 필수로 반영했다. 두 제품 형식으로 내보내기는 검토 후보로 기록했다. |
| 2026-11-29 | 01, 02, 08 | Debian 13 클라우드에서 `0830c5e`의 계산 코어와 검사 프로그램을 .NET SDK 10.0.404, 빈 로컬 NuGet 피드와 새 패키지 캐시로 복원했다. Release 빌드 경고·오류 0개, 검사 7/7 통과. |
| 2026-11-30 | 14, 16–17 | 적분을 별도 후속 항목으로 구체화하고 라플라스·푸리에 변환을 추가했다. 두 항목 모두 스크래치패드 완성 이후로 정했다. |
| 2026-11-30 | 18 | 사내 배포를 위해 첫 버전부터 앱의 UI 언어를 영어로 정했다. |
| 2026-12-01 | 01–12, 18 | 0.1.0 Windows 앱과 예제를 구현했다. 계산 코어 12개 검사 및 Windows 편집·인쇄 인수 시험을 추가했다. [코어 검사](checks/Worksheet.Checks/WorksheetCases.cs) · [Windows 검사](checks/Worksheet.WindowsChecks/Program.cs) |
| 2026-12-01 | 19–21 | 공통 코어·Windows·웹 소스를 분리했다. Windows 소스 빌드 안내를 갱신하고 브라우저 계산과 WPF의 동시 유지보수, 호스트 사이의 문서 호환 기준을 정했다. [구현 계획](docs/WEB_IMPLEMENTATION_PLAN.md) |
| 2026-12-01 | 21 | 단일 식 데모의 공개 배포를 앞당겼다. 브라우저 검사 후 동일한 wwwroot의 [첫 Pages 배포가 성공했다](https://github.com/hwlee03a/wysiwyg-calculation-pad/actions/runs/46626937271). 후속 배포는 실제 공개 주소에서도 계산을 검사한다. |
| 2026-12-01 | 22 | 위첨자·이름용 아래첨자, 선언 변수 강조·자동완성, 선언 변수의 거듭제곱을 두 앱의 수식 편집 첫 작업으로 계획했다. |
| 2026-12-01 | 22–23 | 첨자 3종의 마우스 삽입과 입력키 표시, 이름용 위아래첨자의 빈 칸을 명세했다. 새 수식의 기준선 캐럿을 XOR로 정하고 거듭제곱과 구별하는 표시·호환성 시험을 추가했다. |
| 2026-12-01 | 24 | Insert에 괄호 및 분수 모양 선택을 추가하고, 상하형 분수선의 자동 측정·편집 시 갱신을 두 앱의 인수 기준에 반영했다. |
| 2026-12-01 | 20–24 | 브라우저 다중 영역 편집, 공통 수식 명령, 로컬 파일, worker 표면 계산과 페이지별 인쇄를 연결했다. [웹 검사](checks/web/browser_check.py) · [코어 회귀 검사](checks/Worksheet.Checks/InteractiveMathChecks.cs) |
| 2026-12-01 | 19–24 | 0.2.0 웹·Windows 계산지를 검증했다. Windows에서 첨자 키 입력·메뉴·선택 영역과 두 페이지 PDF를 확인했다. 웹은 파일 열기 완료를 기다리도록 검사를 보강한 뒤, 배포 주소에서 초기 로딩 이후 HTTP·WebSocket 통신 없이 편집·파일·3D·PDF 검사를 통과했다. [배포 소스](https://github.com/hwlee03a/wysiwyg-calculation-pad/commit/55280a8e7794534e5a89c900656491804adea910) · [웹 배포 및 공개 주소 검사](https://github.com/hwlee03a/wysiwyg-calculation-pad/actions/runs/46635771909) · [Windows 편집 및 인쇄 검사](https://github.com/hwlee03a/wysiwyg-calculation-pad/actions/runs/46635305985) |
| 2026-12-01 | 25 | 웹 용지에서 수식을 입력하고 Enter로 이어 쓰는 편집과 방향별 다중 선택·그룹 이동을 추가했다. 클릭 좌표, 실시간 계산, 선택 토글, 교차·포함 판정 및 이동 전 좌표 복원을 확인했다. 배포 직후 첫 공개 검사는 로딩 시간 초과였고, 같은 배포를 다시 열어 전체 검사를 통과했다. [검사 코드](checks/web/canvas_checks.py) |
| 2026-12-01 | 26 | 웹 용지의 빈 삽입 커서에 방향키 이동을 추가했다. 수치 결과를 클릭해 단위를 확정·취소·초기화할 수 있다. Chromium에서 커서 좌표, 수식 안의 방향키, 단위 변경, 실행 취소, 저장·재열기를 확인했다. [브라우저 검사](checks/web/canvas_checks.py) |
| 2026-12-01 | 10, 27 | SMath 1.3 문서에서 args 없는 소괄호가 본문과 결과 단위에서 각각 실패하는 동작을 브라우저로 재현했다. [원인 및 구현 순서](docs/SMATH_IMPORT_PLAN.md) |
| 2026-12-01 | 10, 27 | SMath 1.3 원본의 수식 5개와 메모 1개를 복원했다. 원본을 로컬에서 웹 앱으로 열어 두 결과를 대조하고, 선행 값 편집·저장·재열기를 확인했다. 공통 검사와 두 호스트의 회귀 검사는 [합성 문서](checks/fixtures/grouped-units.sm)를 사용한다. |
| 2026-12-01 | 28 | 공유 단위표에 고정 길이의 연·월·주, 복수형과 공학 단위 별칭을 추가했다. Chromium에서 1년과 1개월의 합, 월 단위 변경, 저장·재열기를 확인했다. |
| 2026-12-01 | 14, 29 | 행·열 벡터의 방향, Excel 범위 붙여넣기, 오른쪽 격자 편집, 크기 변경·실행 취소, 행렬 연산의 두 호스트 인수 기준을 정했다. |
| 2026-12-01 | 30 | 미정의 변수, 차원 오류, SMath 가져오기 경고를 설명 아래로 옮겼다. 폭이 좁은 셀과 오른쪽에 메모가 붙은 셀, 오류 수정, 인쇄 시의 배경·배치를 검사한다. [웹 검사](checks/web/smath_checks.py) · [Windows 검사](checks/Worksheet.WindowsChecks/WpfRenderChecks.cs) |
| 2026-12-01 | 15, 30–31 | SMath Area의 하위 셀과 끝 경계를 복원하고 두 편집기에 접기·펼치기를 추가했다. 원본에서 내부 수식 3개와 메모 2개가 접히고 바깥 결과가 유지됨을 확인했다. 경고는 한 줄, 넘친 문구는 말줄임표와 툴팁으로 표시한다. [공유 검사](checks/Worksheet.Checks/AreaChecks.cs) · [브라우저 검사](checks/web/area_checks.py) |
| 2026-12-01 | 14–16, 29 | 0.3.0 고급 계산을 웹·WPF에 연결했다. 실수 다항식의 해, Newton·구간 탐색, 다변수 문제, 상미분방정식 시간표, 치환·부분적분, 데이터 그래프 및 CSV를 검증한다. [영문 매뉴얼](docs/USER_MANUAL.en.md) · [한국어 매뉴얼](docs/USER_MANUAL.ko.md) |
| 2026-12-01 | 14–16, 29 | 0.3.0에서 기존 파일 기본 설정, 구간 연쇄 비교, 해석적 유리수 1/3, 부정적분의 적분상수, 연립계와 제약조건, 그래프 시점·인쇄 및 행렬 수치 CSV 내보내기를 확인했다. 웹·Windows에 배포한 코드는 [f509c79](https://github.com/hwlee03a/wysiwyg-calculation-pad/commit/f509c79e1fc9f31cbb47dc8054cb38676e0f6637)이다. |
| 2026-12-01 | 32 | 0.3.1에서 두 앱의 Examples 메뉴에 같은 계산지 일곱 개를 넣었다. 각 계산지의 입력 변경과 저장·복원, 웹에서 같은 예제를 다시 열었을 때의 초기값과 그래프 배치를 검사했다. [배포한 소스](https://github.com/hwlee03a/wysiwyg-calculation-pad/commit/62282040f01d0307a77f0110c32cd53ba28bef9e) |
| 2026-12-01 | 33 | 0.3.2에서 단일 방정식 Solver의 입력과 해를 분리했다. 자동·Newton·구간 풀이의 선택 가능한 입력, 복수 실근, 실패 진단을 확인했다. 브라우저 확대율 50·100·150%와 인쇄/PDF에서 방정식과 해의 배치도 확인했다. [배포한 소스](https://github.com/hwlee03a/wysiwyg-calculation-pad/commit/a701f47fe9e3e069e8e664c510b93eb67fd0738f) |
| 2026-12-01 | 34 | 0.3.2에 과거 worker 스크립트를 조합해 보고된 byte array 오류와 네 개의 미표시 그래프를 재현했다. 새 버전은 내용 해시와 무결성을 확인한 스크립트와 단일 JSON 응답을 사용한다. 공개 Pages에서 61점, 4점 XY·XYZ, 25점 곡선을 확인했다. [양쪽에서 검증된 버전](https://github.com/hwlee03a/wysiwyg-calculation-pad/commit/aaaa0d527c8895ad5e02968d01ce86a312548ff8) |
| 2026-12-01 | 16 | 기본 적분을 후속 목록에서 구현 완료로 옮겼다. 해석 적분 규칙을 확장하고 일반 입력·역방향 구간·서로 가까운 두 극점·사용자 함수에 대한 검사를 추가했다. Windows와 공개 Pages에서 asinh(x) + C, −0.549306, 0.145833을 확인했다. [검증한 0.3.4 소스](https://github.com/hwlee03a/wysiwyg-calculation-pad/commit/adc5d7e9647399ed28297ed4b6c15c01c167cd04) |
| 2026-12-01 | 16 | 0.3.4 브라우저에서 이중정적분의 직사각형·삼각형, 순서 교환, 경계 반전, 수치·해석 혼합, 면적 단위(6 m²)를 대조하고 공통 회귀 검사에 추가했다. |
| 2026-12-01 | 16 | 0.3.4 웹 계산지에서 이중 부정적분의 동일 변수·혼합 변수 미지원, 결과에 안쪽 적분이 남는 사례, 첫 적분상수를 직접 포함한 두 단계 입력을 확인했다. |
| 2026-12-01 | 16 | 직사각형 이중정적분에 길이 단위를 넣어 수치 결과를 네 꼭짓점의 해석식과 대조했다. |
| 2026-12-01 | 16 | 직사각형 예제 피적분식의 단일·이중 부정적분 자동 도출 한계를 재현하고, 해석식의 도함수를 대조했다. |
| 2026-12-01 | 16, 35 | 0.3.5에서 7개 SI 차원과 정보 단위의 지수를 기약분수로 보존한다. 분수 차원의 곱·약분·환산, 음수의 홀수근, 적분식과 .wmws 재계산을 [공통 검사](checks/Worksheet.Checks/UnitPowerChecks.cs)에 추가했다. [검증한 소스](https://github.com/hwlee03a/wysiwyg-calculation-pad/commit/ac11e2257c2d625d8366edde66f428cb5d488674) |
