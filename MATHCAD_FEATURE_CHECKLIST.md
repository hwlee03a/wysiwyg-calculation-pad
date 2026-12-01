# 개인용 Mathcad 계산 스크래치패드 구현 체크리스트

첫 버전의 목표는 **종이처럼 수식을 편집하고, 계산 결과를 원하는 공학 단위로 읽는 것**이다. 압력 결과에 `kN`만 입력해도 면적의 역수가 자동으로 붙어야 한다. 같은 계산지에서 함수를 정의하고 기호식을 다룰 수 있어야 하며, 편집을 이어 갈 로컬 파일과 읽고 공유할 PDF를 만들 수 있어야 한다.

조사 기준은 2026년 11월 28일의 **PTC Mathcad Prime 12**다. PTC 비교표에서 자연 수식 입력, 자동 재계산, 단위, 기본 XY 그래프는 Express에도 포함된다. 아래 우선순위는 개인용 계산 스크래치패드에서 자주 쓸 작업을 기준으로 한다. [PTC 공식 기능 비교표][comparison]

## 결과 단위 칸의 동작

Mathcad는 결과 오른쪽에 사용자가 쓸 수 있는 단위 칸을 둔다. 그 칸에 결과와 다른 차원의 단위를 입력하면 왼쪽에 필요한 단위 인자를 곱해 물리량을 보존한다. PTC는 이 동작을 **Unit Balancing**이라고 부른다. [결과 단위 칸][placeholder] · [단위 보완][balance]

아래는 같은 압력 `1 MPa`를 여러 방식으로 읽는 예다. 워크시트 기본 단위계는 SI, 압력의 기본 표시는 Pa로 가정한다.

| 결과 단위 칸에 입력 | 화면에 보이는 결과 | 확인할 동작 |
|---|---|---|
| `kPa` | `1000 kPa` | 압력끼리 환산한다. |
| `N/mm²` | `1 N/mm²` | 직접 조합한 단위도 입력한 표기 그대로 쓴다. |
| `psi` | `≈ 145.038 psi` | 같은 계산지에서 미국 관용 단위로도 읽는다. |
| `kN` | `(1000/m²) · kN` | 입력한 힘 단위를 남기고, 왼쪽에 면적의 역수를 보완한다. |
| `N` | `(1 000 000/m²) · N` | 힘의 접두어를 바꾸면 보완 차원은 같고 계수가 바뀐다. |
| 칸을 비우고 확정 | `1 000 000 Pa` | 워크시트의 기본 표시로 돌아간다. |

구현 기준은 **원래 물리량을 사용자가 입력한 단위 하나로 나눈 몫**이다. 예를 들어 `1 MPa / (1 kN) = 1000/m²`이므로, 몫을 먼저 표시하고 오른쪽에 사용자가 입력한 `kN`을 곱한다. 워크시트 기본 단위계는 보완 단위의 표기를 정한다. 같은 차원이면 몫은 숫자만 남는다. 각 결과 칸에 입력한 단위를 따로 저장하고, 위쪽 값이 바뀌면 그 단위를 유지한 채 몫을 다시 구한다. 이 곱셈 규칙은 배율로 환산하는 단위에 적용한다. 절대온도처럼 오프셋이 있는 단위는 별도 환산이 필요하다. [단위 환산][convert] · [온도 단위][units]

## 단위와 상수 자동완성

첫 버전에 포함할 분야별 단위, 검색 별칭, 환산 규칙과 대표 확인값은 [공학 단위 기본 카탈로그](ENGINEERING_UNITS.md)에 정리한다.

수식이나 결과 단위 칸에서 첫 글자를 치면 커서 옆에 후보가 뜬다. `m`을 입력하면 **m · meter · Length unit**를 첫 행에 선택해 두고, 그 아래에 `mm`(밀리미터), `ms`(밀리초), `min`(분), `mol`(몰)처럼 기호가 같은 글자로 시작하는 후보를 보여 준다. 기호는 대소문자를 구분한다. 예를 들어 `mPa`는 밀리파스칼이고 `MPa`는 메가파스칼이다.

| 후보 목록이 열린 상태에서 | 편집기의 동작 |
|---|---|
| 글자를 더 입력 | 지금까지 입력한 기호로 즉시 목록을 좁힌다. `1 eV`를 쓸 때도 `e`에서 계속 입력하면 `eV` 행이 선택된다. |
| `↑` / `↓` | 선택 행만 옮긴다. 입력 중인 글자와 수식의 커서 위치는 유지한다. |
| `Enter` 또는 `Tab` | 선택한 항목을 수식에 삽입하고 목록을 닫는다. 같은 키 입력이 줄바꿈이나 다음 영역 이동까지 일으키지 않도록 한다. |
| `Esc` | 목록을 닫고 지금까지 친 글자 그대로 사용자 변수로 확정한다. `m`을 친 뒤 `mm` 행으로 이동했더라도 남는 변수는 `m`이다. 같은 글자에서 목록이 즉시 다시 열리지 않는다. |

내장 단위·상수를 확정하면 **해당 기호만 파란색 굵은 글씨**로 바뀐다. 숫자는 본래 서식을 쓰고 선언된 사용자 변수는 #22에서 갈색 이탤릭으로 표시한다. 기호를 선택하면 ‘Length unit · meter’, ‘Mathematical constant · base of the natural logarithm’, ‘User variable’처럼 해석을 확인하거나 바꿀 수 있다. 저장할 때 같은 철자의 변수·단위·상수를 구별해 두고, 다시 열거나 복사해도 선택한 의미를 보존한다. PDF에도 굵기를 유지해 흑백으로 인쇄한 계산지에서 구별할 수 있게 한다. [Mathcad의 이름 레이블][labels]

### 처음 제공할 단위와 상수 예

| 입력 후보 | 분류 | 선택한 뒤의 계산 예 |
|---|---|---|
| `e` 자연로그의 밑, `π` 원주율 | 수학 상수 | `ln(e) = 1`. 기호 계산에서는 `e`와 `π`를 기호로 보존한다. [Mathcad 내장 상수][constants] |
| `eV` 전자볼트 | 에너지 단위 | `1 eV = 1.602176634 × 10⁻¹⁹ J`. 숫자 1과 단위 eV를 각각 편집할 수 있다. [NIST 전자볼트 정의][electronvolt] |
| `g₀` 표준중력가속도 | 공학 기준값 | `g0`로도 찾아 입력한다. `2 kg · g₀ = 19.6133 N`. `g`를 치면 그램과 표준중력가속도가 이름·차원과 함께 별도 행에 뜬다. [BIPM 표준중력가속도 정의][gravity] |
| `c` 진공에서의 빛의 속력, `e_c` 기본 전하 | 물리 상수 | `c = 299792458 m/s`, `e_c = 1.602176634 × 10⁻¹⁹ C`. 기본 전하는 자연로그의 밑과 구별되도록 `e_c`로 표시한다. [BIPM의 SI 정의 상수][siconstants] · [Mathcad 내장 상수][constants] |

같은 카탈로그에 플랑크 상수 `h`, 볼츠만 상수 `k_B`, 아보가드로 상수 `N_A`도 넣는다. 후보 행에는 기호·이름·종류를 표시하고, 차원이 있는 상수에는 값과 단위도 표시한다. [BIPM의 SI 정의 상수][siconstants]

## 우선 구현할 수식 입력 기능

- [ ] **#22 · WPF와 웹 편집 1순위.** 키 입력 순서가 보이는 메뉴에서 위첨자 거듭제곱, 이름용 아래첨자·위아래첨자를 삽입한다. 선언 변수의 갈색 이탤릭·키보드 자동완성, 선언 변수의 제곱·세제곱을 두 앱에서 확인한다. [키 입력별 완료 기준](DETAILED_IMPLEMENTATION_SPEC.md#scripted-variables)

- [ ] **#23 · 정수 XOR와 경고 표시.** 5³ = 125, `5^3` = 6을 확인한다. XOR가 있는 식은 왼쪽 위 `BIT_OPERATION` 태그·필수 테두리·옅은 노란 배경으로 표시한다. [공통 인수 기준](DETAILED_IMPLEMENTATION_SPEC.md#bit-operation)

- [ ] **#24 · Insert에서 괄호와 분수 고르기.** 소·대·중괄호와 좌/우형·사선형·상하형 분수를 삽입한다. 상하형 분수선이 분자·분모 중 더 넓은 식을 따라 늘고 줄어드는지 검사한다. [공통 인수 기준](DETAILED_IMPLEMENTATION_SPEC.md#brackets-and-fractions)

## 첫 버전 구현 체크리스트

0.1.0에 구현한 항목을 표시했다. SMath 가져오기는 구현됐으며 실제 사용 파일을 대조한 뒤 인수를 완료한다. 항목별 검사 범위는 [개발 진행표](PROGRESS.md)에 있다.

- [ ] **기존 SMath Studio 계산지를 파일 열기(Ctrl+O)로 열어 이어 쓰기.** 일반 `.sm`과 압축 `.smz`에서 수식·함수·단위·메모·배치를 복원한다. 입력값을 바꿔 SMath와 같은 답이 나오는지 확인하고 편집본은 `.wmws`로 저장한다. 실제 사용 문서에서 필수 영역이 빠지거나 계산값이 달라지면 호환성 검사 실패로 기록한다. [SMath 읽기 인수 기준](DETAILED_IMPLEMENTATION_SPEC.md#smath-import)
- [x] **영어 UI로 계산지 사용하기.** 기본 실행 상태에서 영어 메뉴로 계산지를 열고, 수식과 메모를 편집해 저장하고 인쇄한다. 미정의 변수를 입력하면 영어 오류 메시지가 표시되는지 확인한다.
- [x] **종이 위에 수식과 메모 쓰기.** 빈 곳을 클릭하고 바로 입력한다. 식 오른쪽에 “펌프 1대 기준”이라고 써 두고, 식과 메모를 각각 이동·복사·삭제하고 실행 취소할 수 있다. [워크시트와 영역][regions]
- [x] **분수를 두 방식으로 직접 입력하기.** 한 줄에 `(a+b)/(c+d)`로 쓰거나, 분수선 위에 `a+b`, 아래에 `c+d`를 쓴다. 두 표기 사이를 전환해도 분자·분모의 묶음이 유지된다. 방향키로 분모를 고친 뒤 분수 밖으로 나와 다음 항을 더할 수 있다. [수식 입력][entry] · [수식 편집][editing]
- [x] **지수·로그·루트 안팎 편집하기.** 지수 칸에 `n+1` 전체를 넣고 빠져나와 본문 입력을 계속한다. `ln(x)`와 밑을 지정하는 `log₂(8) = 3`을 지원하며, 밑과 인수를 각각 고칠 수 있다.
- [x] **문맥에 맞는 소괄호와 중괄호 쓰기.** 함수 정의와 호출은 `f(x)`처럼 소괄호를 만든다. 일반 수식 묶음에는 `()`와 `{}`를 모두 쓸 수 있다. ‘선택한 식 묶기’의 기본 동작으로 단순한 항에는 `()`를, 이미 소괄호가 있는 식의 바깥에는 `{}`를 제안한다. 사용자가 직접 고른 모양을 저장한다. 일반 묶음의 모양을 바꿔도 연산 순서와 계산값은 같다. 예를 들어 `{2 × (3+4)}²`는 196이다.
- [x] **내용에 맞춰 괄호 높이 자동 조정하기.** 소괄호와 중괄호 각각이 감싸는 식의 위끝·아래끝에 맞춰 좌우 한 쌍이 함께 늘고 줄어든다. 중첩된 식은 안쪽부터 배치한다. 분모 안의 짧은 괄호는 한 줄 크기를 유지하고, 상하 분수 전체를 감싼 괄호는 분자와 분모를 모두 덮는다. 편집 화면과 PDF에 같은 배치 규칙을 쓴다. [MathML Core의 수식 배치 규칙][mathml]
- [x] **변수와 다인자 함수 정의하기.** `x := 3` 뒤에 `x² =`를 쓰면 9가 나온다. `p(F, A) := F/A`를 정의하면 `p(2 kN, 20 cm²)`을 압력으로 평가한다. 함수의 매개변수는 함수 안에서만 쓰고, 본문을 고치면 호출한 식도 다시 계산한다. [함수 정의][function]
- [x] **수치 평가와 기호 계산 쓰기.** `=`는 수치 결과를, `→`는 기호 결과를 표시한다. 첫 범위로 식 단순화, 전개, 인수분해, 기호 미분을 제안한다. 값을 지정하지 않은 `x`에 대해 `(x+1)²`를 전개하면 `x²+2x+1`을 얻고, 사용자 함수 `f(t) := t²+1`에 대해 `f(x)`를 `x`로 미분하면 `2x`가 된다. [기호 계산 엔진][symbolic] · [기호 계산 예제][examples]
- [x] **기본 실수 계산하기.** 사칙연산, 거듭제곱, 제곱근, π, 삼각함수, 지수·로그를 지원한다. 예를 들어 `2 + 3 × 4`는 14, `(2 + 3) × 4`는 20, `sin(π/2)`는 1이다. [PTC 공식 기능 비교표][comparison]
- [x] **종이에 적힌 순서대로 다시 계산하기.** 일반 정의는 위에서 아래로, 같은 줄에서는 왼쪽에서 오른쪽으로 읽는다. `x := 2`, `x =`, `x := 5`, `x =`를 차례로 쓰면 두 결과는 2와 5다. 첫 정의를 3으로 고치면 첫 결과만 3이 된다. 식을 끌어 순서를 바꿨을 때도 새 위치의 정의를 쓴다. [평가 순서][order] · [재계산][recalc]
- [x] **단위를 붙인 채 계산하기.** 길이·시간·질량과 자주 쓰는 파생 단위부터 지원한다. `1 m + 25 cm`는 `1.25 m`, `12 L / (3 L/min)`은 `4 min`이다. 같은 결과의 표시 단위를 초로 바꾸면 `240 s`가 된다. [단위와 차원 검사][units]
- [x] **단위와 상수를 키보드로 선택하기.** 첫 글자에서 후보를 열고 위 키 동작을 지원한다. 내장 항목과 같은 이름의 변수를 한 계산지에서 함께 사용하며, 계산·표시·저장에 각각의 의미가 반영된다. 결과 단위 칸에서는 현재 결과와 차원이 다른 단위도 검색할 수 있다. 압력 칸에서 `kN`을 선택하면 단위 보완을 적용한다.
- [x] **결과마다 공학 단위를 직접 지정하기.** 위 압력 표의 단일·복합·타 단위계·부분 단위 입력을 모두 지원한다. 결과 칸에 입력한 단위는 표시 방식에만 적용한다. 예를 들어 압력을 `kN`으로 표시한 상태에서도 아래 식에서 그 압력에 면적을 곱하면 힘이 나온다. [단위 보완][balance]
- [x] **오류가 난 식 찾기.** `1 m + 1 s`에서는 더할 수 없는 두 차원을, 정의되지 않은 변수에서는 해당 이름을 표시한다. 앞선 정의가 깨지면 그 값을 쓰는 식의 이전 답도 무효로 표시한다. 다른 곳의 `2 + 2 =`는 계속 4를 보여 준다. [단위 검사][units] · [미정의 이름 표시][function]
- [x] **저장하고 이어 쓰기.** 로컬 파일에 수식 구조, 영역 위치, 한글 메모, 결과의 표시 단위를 저장한다. 다시 열어 분모를 편집하면 아래 결과도 갱신된다. 첫 구현은 자체 파일 형식으로 잡는다. Mathcad Prime의 기본 워크시트 형식은 MCDX다. [파일 형식][formats]
- [x] **계산지를 PDF로 출력하기.** 분수의 두 표기, 지수와 로그의 밑, 기호 계산 결과, 사용자가 지정한 단위와 보완 단위, 한글 메모를 화면 배치대로 출력한다. 두 페이지짜리 계산지에서 긴 수식과 분모가 잘리지 않고, 마지막 편집의 재계산 결과가 인쇄되는지 확인한다. [Mathcad의 PDF 출력][formats]

- [x] **워크시트에서 3D 표면 그래프 조작하기.** 사용자 함수 `z = f(x,y)`와 두 축 범위로 표면을 그리고 축 이름·단위를 표시한다. 드래그로 회전·평행 이동하고 휠로 확대·축소한다. 전체 맞춤을 제공하고, 수식 변경·파일 재열기·PDF 출력 시 선택한 시점을 유지한다. [C# 및 WPF 구현 계획](WPF_IMPLEMENTATION_PLAN.md)

### 첫 버전 완료 판정용 계산지

| 워크시트에서 할 일 | 기대 결과 |
|---|---|
| “탱크 채우는 시간”이라고 적고 `V := 12 L`, `Q := 3 L/min`, `t := V/Q`를 위에서 아래로 입력한다. | `t =`를 두 곳에 쓰고 각각 분과 초를 선택하면 `4 min`, `240 s`가 보인다. |
| 유량의 숫자 3을 2로 고친다. | 두 결과가 즉시 `6 min`, `360 s`로 바뀐다. |
| 유량 정의를 `t := V/Q` 아래로 옮긴다. | 시간 정의에 미정의 변수 `Q`가 표시되고 두 결과도 무효가 된다. 실행 취소하면 두 값이 복구된다. |
| 저장하고 닫았다가 다시 열어 부피를 `6 L`로 고친다. | 한글 메모와 영역 위치가 복원되고 두 결과가 `3 min`, `180 s`로 바뀐다. |
| 새 계산지에 `p(F, A) := F/A`, `area := 20 cm²`, `P := p(2 kN, area)`를 쓴다. 세 결과 칸에서 `P`를 각각 `MPa`, `kN`, `psi`로 표시한다. | `1 MPa`, `(1000/m²) · kN`, `≈ 145.038 psi`가 동시에 보인다. 아래에 `P · area`를 평가하고 `kN`을 지정하면 `2 kN`이 나온다. |
| 면적을 `40 cm²`로 고친 뒤 저장하고 다시 연다. | 같은 세 칸에 각각 `0.5 MPa`, `(500/m²) · kN`, `≈ 72.519 psi`가 보인다. |
| 같은 문서에서 `(2+4)/(1+2)`를 한 줄 분수와 상하 분수로 각각 입력한다. 이어서 `log₂(8)`과 `f(t) := t²+1`의 기호 미분, 한글 메모를 추가하고 PDF로 출력한다. | 두 분수의 값은 모두 2이고 각각 선택한 모양으로 인쇄된다. PDF에서도 로그의 밑 2와 결과 3, 도함수 `2t`, 압력의 보완 단위와 메모를 읽을 수 있다. |
| 새 계산지에 `f(x) := x²`를 정의하고 `f({6/(1+2)} + 1)`을 입력한다. 나눗셈을 상하 분수로 바꾼 뒤 PDF로 출력한다. 다시 분수 전체를 숫자 2로 바꾼다. | 결과는 세 경우 모두 9다. 상하 분수일 때 화면과 PDF에서 중괄호와 함수의 소괄호가 분수 높이를 감싸고, 분모의 `(1+2)`는 한 줄 높이다. 2로 치환하면 바깥 괄호 두 쌍도 다시 줄어든다. |
| `m`을 치고 `Esc`로 변수를 선택해 `m := 5 kg`을 정의한다. 새 식 두 개에 각각 `2 m`을 입력해 첫 식에서는 미터를 `Enter`로, 둘째 식에서는 변수를 `Esc`로 확정한다. | 길이를 cm로 표시하면 `200 cm`, 변수와 곱한 결과는 `10 kg`이다. 첫 식의 미터만 굵은 파란색이다. 저장 후 다시 열어도 두 식의 의미가 유지된다. |
| `m`에서 화살표로 밀리미터를 골라 `Tab`으로 확정한다. 이어 다른 식에 `ln(e)`, `1 eV`, `2 kg · g₀`를 입력해 각 내장 후보를 선택한다. | 선택한 `mm`이 현재 식에 삽입된다. 나머지 세 식은 각각 `1`, `1.602176634 × 10⁻¹⁹ J`, `19.6133 N`으로 평가된다. |
| `L := 1 m`, `p₀ := 2 MPa`, `p(x,y) := p₀·(1 − (x/L)² − (y/L)²)`를 두 축 −1 m부터 1 m까지 그린다. 회전·줌·이동 후 `p₀`를 3 MPa로 바꾸고 저장·재열기와 PDF 출력을 한다. | 중심값은 2 MPa에서 3 MPa로 바뀐다. 카메라 조작만 할 때 계산 횟수는 증가하지 않는다. 파일과 PDF에서 선택한 방향·배율과 축 단위를 확인한다. |

## 추가로 추천하는 기능

| 추천 시점 | 기능 | 실제로 쓰는 예 |
|---|---|---|
| 수식 편집기를 만들 때 | 부분식 선택·감싸기·실행 취소 | 이미 쓴 식에서 분모 전체만 키보드로 선택하고 `{}`로 감싸거나 다른 식으로 교체한다. 실행 취소 한 번으로 원래 분모를 복원한다. [Mathcad의 부분식 선택][selection] |
| PDF 출력을 만들 때 | 수치·단위 대입 과정 표시 (0.3.0) | `F = 2 kN`, `A = 20 cm²`일 때 한 줄에 `F/A = (2 kN)/(20 cm²) = 1 MPa`를 보인다. 대입 단계를 켠 결과 칸은 PDF에도 그대로 출력한다. [Mathcad의 값 대입 예제][explicit] |
| 조건에 따라 식을 나눌 때 | 구간별 정의 함수 (0.3.0) | 예를 들어 인장만 받는 스프링은 변위가 양수이면 `k·x`, 0 이하이면 `0 N`으로 정의한다. ‘구간별 함수’를 삽입하면 왼쪽 중괄호 하나가 조건 행 전체를 감싸고, 조건을 추가할 때 함께 늘어난다. |

## 첫 버전 이후의 Mathcad 기능

0.3.0에서 추가한 계산과 남은 후보를 함께 기록한다. 새 기능의 입력 방법과 적용 범위는 [사용자 매뉴얼](docs/USER_MANUAL.ko.md)에 있다.

| 우선순위 | Mathcad 기능 | 개인용으로 쓸 상황과 구현 범위 | PTC 근거 |
|---|---|---|---|
| 0.3.0 | 범위 변수와 XY 그래프 | 유량을 1부터 10 L/min까지 바꿔 가며 충전 시간을 한 곡선으로 본다. 시작값·간격·끝값, 축 단위, 입력 변경 시 다시 그리기부터 구현한다. | [범위 변수][range] · [그래프 축 단위][plotunits] |
| 0.3.0 | 벡터·행렬·표와 데이터 입출력 | Excel 범위를 행렬·행 벡터·열 벡터로 붙여넣고 오른쪽 패널에서 편집한다. 크기 변경, 원소 조회, 행렬 곱·전치·내적을 두 앱에서 검증한다. CSV 입출력과 측정값의 평균·그래프를 제공한다. [구현 계획](docs/MATRIX_VECTOR_PLAN.md) | [벡터·행렬 예제][examples] · [데이터 파일][data] |
| 0.3.0 | 수치 방정식 풀이와 수치 미분 | 목표값에서 입력을 역산할 때는 구간 내 근 하나를 찾는다. 변화율은 한 점에서 수치 미분으로 구한다. | [수치 계산][overview] · [근 찾기][solve] |
| 0.3.0 | 결과 서식과 공학 표기 | 소수 자릿수·과학 표기법을 선택하고 그리스 문자 입력을 추가한다. 결과 반올림은 화면 표시에만 적용한다. | [결과 서식][formatting] · [변수 이름과 아래첨자][function] |
| 0.3.0 | Solve Block, 최적화, 미분방정식 | 여러 미지수를 동시에 풀거나 제약 아래 최솟값을 구할 때 초기 추정값·제약식·해를 한 영역에 둔다. 시간에 따른 상태를 계산할 때는 상미분방정식 풀이를 추가한다. | [Solve Block 예제][examples] · [미분방정식 풀이][overview] |
| 필요할 때 | 복소수·워크시트 프로그래밍 | 교류 계산에는 복소수와 극형식을, 여러 단계의 반복 절차에는 함수 안의 지역 변수·조건·반복을 추가한다. | [복소수 입력][entry] · [프로그램 예제][examples] |
| 필요할 때 | 통계·회귀·보간·신호 처리 | 실측점 사이 값을 추정하면 보간, 계수를 추정하면 회귀, 주파수 성분을 확인하면 FFT부터 선택한다. | [분석 함수 예제][examples] · [제품 기능][product] |
| 필요할 때 | 고급 단위와 그래프 | 온도 계산에는 절대온도와 온도차를 구분한다. 방향별 데이터에는 극좌표 그래프, 두 변수의 함수에는 등고선을 추가한다. | [온도와 사용자 단위][units] · [그래프 종류][comparison] |
| 필요할 때 | 계산 문서 정리·재사용 | 계산 중간 단계를 접고 펼치는 Area는 0.2.6에서 구현했다. 다음 후보로 자주 쓰는 상수·함수를 다른 워크시트에서 불러오는 기능이 있다. 정형 보고서를 반복해서 만들 때 이미지와 템플릿을 추가한다. | [접는 영역][areas] · [워크시트 참조][order] · [템플릿 형식][formats] |
| 필요할 때 | 대화형 컨트롤·외부 연동·파일 호환 | 입력 조건을 목록에서 고를 때는 콤보 상자, 기존 통합 문서를 계속 쓸 때는 Excel 연동, 모델 치수를 구동할 때는 Creo 연동을 검토한다. 기존 Mathcad 계산지를 옮길 필요가 생기면 MCDX 가져오기를 별도 과제로 잡는다. | [컨트롤과 Excel][comparison] · [Creo 연동][product] · [MCDX][formats] |

부정적분·정적분은 [진행표 16번](PROGRESS.md#integration-16)에 구현 범위와 검증 결과를 기록했다. 라플라스·푸리에 변환은 별도 후속 항목인 17번이다.

- [x] **부정적분과 정적분.** 예를 들어 `∫ x² dx`는 `x³/3 + C`로 표시한다. `∫₀¹ x² dx`는 해석적 계산을 선택하면 `1/3`, 수치 계산을 선택하면 그 근삿값을 표시한다.
- [ ] **라플라스 변환과 푸리에 변환.** 워크시트에서 함수와 변환 종류를 지정해 변환 결과를 구한다.

## 구현 순서

1. **압력 한 줄로 결과 단위 칸을 검증한다.** 고정된 `1 MPa`에 대해 위 표의 단위를 자동완성으로 선택한다. 표시 계수와 보완 단위를 확인한 뒤, 같은 계산지에서 미터와 사용자 변수 `m`을 각각 선택해 계산한다.
2. **수식 하나를 세 표기로 편집한다.** 분수의 좌/우형·사선형·상하형을 전환하고 지수·로그·괄호를 고쳐도 같은 수식 구조를 평가하는지 확인한다. 중첩된 소괄호와 중괄호를 넣고, 각 쌍이 자신이 감싸는 항의 높이를 따르는지 확인한다.
3. **계산지에서 함수와 기호 계산을 연결한다.** 수식·메모를 배치하고, 압력 함수의 인수나 본문을 고쳤을 때의 재계산과 미정의 문자를 포함한 기호 연산을 검증한다.
4. **3D 그래프를 조작한다.** 압력 함수를 표면으로 그리고 카메라 회전·줌·이동과 입력 변경 후 재계산을 검증한다.
5. **편집 파일과 PDF를 확인한다.** 탱크와 압력 예제를 저장하고 다시 열어 편집한다. PDF에서 수식 배치, 결과 단위, 한글과 3D 그래프 시점을 확인한다. 세부 순서와 회사 PC 빌드 절차는 [WPF 구현 계획](WPF_IMPLEMENTATION_PLAN.md)을 따른다.

[comparison]: https://ptc-p-001.sitecorecontenthub.cloud/api/public/content/f2f66746d0f94b78bb6791d7cc5eaa69?v=69efb89e
[product]: https://www.ptc.com/en/products/mathcad
[regions]: https://support.ptc.com/help/mathcad/r12.0/en/PTC_Mathcad_Help/about_worksheets_and_regions.html
[entry]: https://support.ptc.com/help/mathcad/r12.0/en/PTC_Mathcad_Help/to_enter_math_expressions.html
[editing]: https://support.ptc.com/help/mathcad/r12.0/en/PTC_Mathcad_Help/Tutorials/gs_tutorial/task2-2_editing_an_equation.html
[function]: https://support.ptc.com/help/mathcad/r12.0/en/PTC_Mathcad_Help/to_define_a_function.html
[order]: https://support.ptc.com/help/mathcad/r12.0/en/PTC_Mathcad_Help/to_reference_worksheets.html
[recalc]: https://support.ptc.com/help/mathcad/r12.0/en/PTC_Mathcad_Help/about_controlling_region_calculation.html
[units]: https://support.ptc.com/help/mathcad/r12.0/en/PTC_Mathcad_Help/about_units.html
[balance]: https://support.ptc.com/help/mathcad/r12.0/en/PTC_Mathcad_Help/unit_balancing.html
[placeholder]: https://support.ptc.com/help/mathcad/r12.0/en/PTC_Mathcad_Help/unit_placeholders.html
[convert]: https://support.ptc.com/help/mathcad/r12.0/en/PTC_Mathcad_Help/to_convert_units.html
[formats]: https://support.ptc.com/help/mathcad/r12.0/en/PTC_Mathcad_Help/about_file_formats.html
[range]: https://support.ptc.com/help/mathcad/r12.0/en/PTC_Mathcad_Help/range_variables.html
[plotunits]: https://support.ptc.com/help/mathcad/r12.0/en/PTC_Mathcad_Help/about_units_and_complex_numbers_in_plots.html
[data]: https://support.ptc.com/help/mathcad/r12.0/en/PTC_Mathcad_Help/about_functions_for_reading_and_writing_files.html
[overview]: https://support.ptc.com/help/mathcad/r12.0/en/PTC_Mathcad_Help/about_using_mathcad.html
[solve]: https://support.ptc.com/help/mathcad/r12.0/en/PTC_Mathcad_Help/finding_roots.html
[examples]: https://support.ptc.com/help/mathcad/r12.0/en/PTC_Mathcad_Help/index_of_example_topics.html
[formatting]: https://support.ptc.com/help/mathcad/r12.0/en/PTC_Mathcad_Help/formatting_results.html
[symbolic]: https://support.ptc.com/help/mathcad/r12.0/en/PTC_Mathcad_Help/about_symbolic_calculation.html
[areas]: https://support.ptc.com/help/mathcad/r12.0/en/PTC_Mathcad_Help/about_areas.html
[mathml]: https://www.w3.org/TR/mathml-core/
[selection]: https://support.ptc.com/help/mathcad/r12.0/en/PTC_Mathcad_Help/about_math_expressions.html
[labels]: https://support.ptc.com/help/mathcad/r12.0/en/PTC_Mathcad_Help/to_apply_a_label.html
[explicit]: https://support.ptc.com/help/mathcad/r12.0/en/PTC_Mathcad_Help/example_explicit_calculation.html
[constants]: https://support.ptc.com/help/mathcad/r12.0/en/PTC_Mathcad_Help/built-in_constants_and_variables.html
[electronvolt]: https://www.nist.gov/pml/special-publication-330/sp-330-section-4
[gravity]: https://www.bipm.org/en/committees/cg/cgpm/3-1901/resolution-2
[siconstants]: https://www.bipm.org/en/measurement-units/
