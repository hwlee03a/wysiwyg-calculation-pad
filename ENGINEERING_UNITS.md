# 공학 단위 기본 카탈로그

첫 버전 자동완성에 포함할 단위 사양이다. 아래 기호는 검색 예시이기도 하다. 표에 있는 조합은 후보로 직접 고를 수 있고, 사용자가 단위의 곱·몫·거듭제곱을 입력해 새 조합도 만들 수 있다.

| 물리량 | 기본 제공 기호와 조합 |
|---|---|
| 길이 | nm, µm, mm, cm, m, km, in, ft, yd, mi, nmi, mil(0.001 in), Å |
| 면적 | mm², cm², m², km², ha, in², ft², acre |
| 부피 | mm³, cm³, m³, µL, mL, L, in³, ft³, yd³, US gal(액량), imp gal |
| 시간 | ns, µs, ms, s, min, h, d, wk, mo, yr |
| 질량 | µg, mg, g, kg, t, oz, lb, slug, US short ton, UK long ton |
| 각도·입체각 | rad, mrad, °, arcmin, arcsec, rev(회전), sr |
| 속도 | mm/s, m/s, m/min, km/h, ft/s, ft/min, mph, kn(노트) |
| 가속도 | m/s², mm/s², ft/s², Gal. 표준중력가속도 g₀도 배수로 사용 |
| 주파수·회전속도 | Hz, kHz, MHz, GHz, rpm, rev/s, rad/s, °/s |
| 힘 | N, kN, MN, dyn, gf, kgf, tf(미터톤힘), lbf, kip |
| 압력·응력·탄성계수 | Pa, hPa, kPa, MPa, GPa, N/mm², kN/m², bar, mbar, atm, Torr, mmHg(관용값), psi, ksi, psf, kgf/cm² |
| 선하중·강성 | N/m, kN/m, N/mm, lbf/ft, lbf/in |
| 토크·모멘트 | N·m, N·mm, kN·m, lbf·in, lbf·ft |
| 단면·관성 | mm³, cm³(단면계수), mm⁴, cm⁴, in⁴(단면 2차 모멘트), kg·m², lb·ft²(질량 관성모멘트) |
| 변형률 | 1, %, µε(마이크로스트레인), mm/m |
| 에너지·열량 | J, kJ, MJ, Wh, kWh, MWh, eV, keV, MeV, calₜₕ, kcalₜₕ, Btu_IT |
| 동력·열전달률 | W, kW, MW, hp(기계마력), PS(미터마력), Btu_IT/h, TR(미국 냉동톤) |
| 밀도·비중량 | kg/m³, g/cm³, kg/L, lb/ft³, kN/m³, lbf/ft³ |
| 체적·질량 유량 | m³/s, m³/h, L/s, L/min, mL/min, ft³/min(cfm), US gal/min, imp gal/min, kg/s, kg/h, t/h, lb/h |
| 점도·표면장력 | Pa·s, mPa·s, P, cP(점성계수), m²/s, St, cSt(동점성계수), N/m, mN/m |
| 온도·온도차 | K, °C, °F, °R(랭킨). 온도차는 ΔK, Δ°C, Δ°F, Δ°R |
| 열물성·열전달 | J/K, J/(kg·K), kJ/(kg·K), W/(m·K), W/(m²·K), W/m², K/W, m²·K/W, m²/s, K⁻¹ |
| 전류·전하·전압 | A, mA, µA, kA, C, mC, Ah, mAh, V, mV, kV |
| 회로·교류 전력 | Ω, kΩ, MΩ, S, mS, F, µF, nF, pF, H, mH, µH, VA, kVA, var, kvar |
| 전기·자기장과 물성 | V/m, kV/mm, A/m, A/mm², Ω·m, S/m, F/m, H/m, Wb, T, mT, G(가우스) |
| 물질량·농도·확산 | mol, mmol, kmol, mol/L, mmol/L, mol/m³, mg/L, kg/m³, g/mol, kg/kmol, m²/s, mol/s, kat |
| 빛·방사선 | cd, lm, lx, cd/m², Bq, Gy, Sv |
| 정보·전송률 | bit, B(바이트), kbit/s, Mbit/s, Gbit/s, MB/s, GB, KiB, MiB, GiB |

## 입력과 환산 규칙

- 시간 단위는 수식과 결과 단위 칸 모두에서 아래 이름을 받는다. 자동완성으로 고르면 표시 기호로 입력된다. 월과 년은 이 계산지에서 각각 30.436875일과 365.2425일로 고정한다.

| 표시 기호 | 입력 가능한 다른 이름 | 초 환산값 |
|---|---|---:|
| s | sec, secs, second, seconds | 1 |
| min | mins, minute, minutes | 60 |
| h | hr, hrs, hour, hours | 3,600 |
| d | day, days | 86,400 |
| wk | wks, week, weeks | 604,800 |
| mo | mos, month, months | 2,629,746 |
| yr | yrs, year, years | 31,556,952 |

- `wk`와 `mo`는 UCUM의 주·월 기호를 따른다. 시간·분·초의 표시 기호는 `h`, `min`, `s`이며 `hrs`, `mins`, `sec` 등은 키보드 입력 별칭이다. [UCUM 단위 명세](https://ucum.org/ucum) · [NIST 단위 기호와 관용 약어](https://www.nist.gov/pml/special-publication-811/nist-guide-si-chapter-6-rules-and-style-conventions-printing-and-using)
- 다른 입력 예로 `msec`(ms), `usec`(µs), `nsec`(ns), `foot`·`feet`(ft), `inch`·`inches`(in), `lbs`(lb), `amps`(A), `kt`·`kts`(kn)가 있다. 길이·부피에는 미국식과 영국식 철자(`meter`·`metre`, `liters`·`litres` 등)를 모두 쓸 수 있다. [전체 단위와 별칭](src/shared/Worksheet.Core/Units/catalog.tsv)

- SI 접두어는 적용 가능한 단위에 붙인다. 질량 접두어는 g를 기준으로 붙인다. 기호의 대소문자를 보존하고, 키보드 별칭으로 `um`과 `μm`은 µm, `ohm`은 Ω, `m^2`는 m², `kph`는 km/h를 찾는다. [BIPM SI](https://www.bipm.org/en/measurement-units/)
- `gal`, `gpm`, `ton`, `hp`, `Btu`처럼 정의가 여러 개인 검색어는 후보에 지역이나 정의를 표시한다. 관용 단위의 환산은 선택한 정의를 따른다. [NIST 공학 단위 환산표](https://www.nist.gov/pml/special-publication-811/nist-guide-si-appendix-b-conversion-factors/nist-guide-si-appendix-b8)
- 같은 차원의 토크와 에너지, 주파수와 각속도는 물리량 이름도 기록한다. 예를 들어 토크 결과에는 N·m를 우선 제시하고, 60 rpm은 1 rev/s 또는 2π rad/s로 표시한다.
- 기준 조건이 필요한 단위는 별도 취급한다. 게이지압과 절대압 사이에는 기준 압력이 필요하고, 기체의 표준 체적 유량에는 기준 온도·압력이 필요하다. ppm·ppb에는 질량비·몰비·체적비를 표시한다. dB·dBm 같은 로그 표시는 일반 단위 곱셈과 별도의 변환식으로 다룬다.

## 대표 확인값

| 입력 | 기대 결과 |
|---|---|
| 1 kn → km/h | 1.852 km/h |
| 1 MPa → N/mm² | 1 N/mm² |
| 1 MPa의 결과 칸에 kN 입력 | (1000/m²) · kN |
| 1 L/min → m³/h | 0.06 m³/h |
| 1 cP → Pa·s | 0.001 Pa·s |
| 1 kWh → MJ | 3.6 MJ |
| 32 °F → °C, 18 Δ°F → Δ°C | 0 °C, 10 Δ°C |
| 1 US gal과 1 imp gal → L | 각각 3.785411784 L, 4.54609 L |
