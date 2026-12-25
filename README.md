<p align="center">
  <img src="assets/swiftfinder-logo-showcase.png" alt="SwiftFinder Logo" width="760" />
</p>

<h1 align="center">SwiftFinder</h1>

<p align="center">
  <strong>초경량 네이티브 Windows 파일 탐색기</strong><br/>
  Toss Design System(TDS)의 명쾌한 위계·인터랙션 × Apple HIG(macOS Finder)의 3단 레이아웃·미니멀 크롬
</p>

<p align="center">
  <a href="https://github.com/Sgh1101/swift-finder/releases/latest/download/SwiftFinder.exe">
    <img src="https://img.shields.io/badge/Windows%20%EB%B0%94%EB%A1%9C%20%EB%8B%A4%EC%9A%B4%EB%A1%9C%EB%93%9C-SwiftFinder.exe%20(362KB)-3182F6?style=for-the-badge&logo=windows&logoColor=white" alt="Download SwiftFinder.exe" />
  </a>
</p>

<p align="center">
  <img src="https://img.shields.io/badge/Platform-Windows%2010%20%2F%2011%20(x64)-3182F6?style=flat-square" alt="Windows" />
  <img src="https://img.shields.io/badge/Binary-~362%20KB%20Single%20EXE-00C471?style=flat-square" alt="Binary Size" />
  <img src="https://img.shields.io/badge/Dependencies-Zero%20(Native%20Win32%20%2B%20WPF)-4E5968?style=flat-square" alt="Zero Dependencies" />
  <img src="https://img.shields.io/badge/License-MIT-8B5CF6?style=flat-square" alt="MIT License" />
</p>

---

## 다운로드 및 실행

위 **Windows 바로 다운로드** 버튼을 누르면 `SwiftFinder.exe`가 즉시 다운로드되며, 별도 설치 없이 바로 실행할 수 있습니다. (Windows 10/11 기본 내장 .NET 4.8만 사용하므로 외부 런타임이 전혀 필요 없습니다.)

---

## 핵심 특징

### 1. 압도적인 속도와 가벼움
- **단일 ~362 KB 네이티브 x64 실행 파일**: Electron/Chromium 없이 순수 Win32 + WPF로 제작
- **Win32 고속 디렉터리 스캔**: `FindFirstFileExW` (`FindExInfoBasic` + `FIND_FIRST_EX_LARGE_FETCH`) 직접 호출로 `C:\Windows\System32` (4,700+ 항목)도 **~16ms** 만에 스캔
- **UI 가상화 & 비동기 썸네일 LRU 캐시**: 대용량 폴더에서도 부드러운 스크롤

### 2. Toss × Apple 디자인 시스템
- **시멘틱 라이트 / 다크 모드**: Toss Blue(`#3182F6`), 깔끔한 그레이 계층, 1px 헤어라인 구분선, 원클릭 테마 전환
- **3단 Split View**: 접이식 사이드바(즐겨찾기·컬러 태그·연결된 기기·드라이브 용량 바) · 가상화 파일 영역 · 우측 Quick Look 미리보기 인스펙터
- **자체 제작 벡터 아이콘 & Apple 슈퍼엘립스 로고**: 저해상도 비트맵이나 이모지 없이 모든 UI 요소가 고해상도 벡터로 렌더링

### 3. 파워 유저 생산성 도구 내장
- **⚡ 번개 검색 (`Ctrl + Space`)**: 전체 PC 인메모리 인덱싱, **한글 초성 검색(`ㅂㅌ` → `바탕 화면`)**, `ext:mp4`, `size:>100mb`, `folder:` 문법 지원
- **📊 저장 공간 · 폴더 통계 대시보드 (`Ctrl + Shift + A`)**: Apple 스타일 유형별 스택 용량 바, 상위 용량 폴더 TOP 10, 대용량 파일 TOP 15 원클릭 정리, 확장자 분포
- **✨ 스마트 파일 정리 & 중복 제거 (`Ctrl + Shift + O`)**: 유형별·연도/월별·확장자별 자동 정리(미리보기 + `Ctrl + Z` 완벽 복구) + SHA-256 중복 파일 클리너
- **📱 USB 스마트폰(MTP) 지원**: 드라이브 문자가 없는 Android/갤럭시 등 USB 연결 기기를 사이드바 `연결된 기기`에 자동 인식하고 실시간 핫플러그·파일 전송 지원
- **듀얼 페인 분할 보기 (`Ctrl + Shift + D`)**: 좌우 2개 폴더 나란히 탐색 및 창 간 드래그 앤 드롭 / `F6` 복사
- **커맨드 팔레트 (`Ctrl + K`)**: Spotlight 스타일 명령어·즐겨찾기·최근 방문 폴더 즉시 이동
- **자체 ZIP 압축/해제 & ZIP 미리보기**: 압축을 풀지 않고 인스펙터에서 내부 파일 목록 미리보기
- **스마트 일괄 이름 바꾸기 (`F2`) · Apple 컬러 태그 · SHA-256 해시 복사 · 실행 취소 (`Ctrl + Z`)**

---

## 주요 단축키

| 단축키 | 동작 |
|---|---|
| `Ctrl + Space` / `Ctrl + Shift + F` | ⚡ 번개 검색 (전체 PC 즉시 검색) |
| `Ctrl + Shift + A` | 📊 저장 공간 · 폴더 통계 분석 대시보드 |
| `Ctrl + Shift + O` | ✨ 스마트 파일 정리 & 중복 파일 제거 |
| `Ctrl + K` | ⌘ 커맨드 팔레트 |
| `Ctrl + Shift + D` | 듀얼 페인 분할 보기 토글 (`F6` 반대쪽 창으로 복사) |
| `Space` | 우측 Quick Look 미리보기 패널 토글 |
| `Ctrl + L` | 경로 바 직접 입력 |
| `Ctrl + F` | 현재 폴더 빠른 필터 (`Enter`로 하위 폴더 전체 검색) |
| `Ctrl + T` / `Ctrl + W` / `Ctrl + Tab` | 새 탭 / 탭 닫기 / 탭 전환 |
| `Ctrl + B` | 사이드바 접기 / 펼치기 |
| `Ctrl + Shift + N` | 새 폴더 만들기 |
| `F2` | 이름 바꾸기 (2개 이상 선택 시 일괄 이름 바꾸기) |
| `Ctrl + Z` | 실행 취소 (이름 변경, 일괄 변경, 스마트 정리, 새 폴더) |
| `Del` / `Shift + Del` | 휴지통으로 보내기 / 영구 삭제 |
| `Alt + ← / → / ↑` | 뒤로 / 앞으로 / 상위 폴더 (마우스 측면 버튼 지원) |
| `Alt + Enter` | Windows 파일 속성 창 |

---

## 소스에서 직접 빌드하기

별도 SDK나 Visual Studio 설치 없이 **Windows 기본 내장 C# 컴파일러(`csc.exe`)**만으로 즉시 빌드됩니다.

```powershell
git clone https://github.com/Sgh1101/swift-finder.git
cd swift-finder
powershell -ExecutionPolicy Bypass -File .\build.ps1
```

로고(`swiftfinder.ico` 및 `1024px PNG`)만 다시 생성하려면:
```powershell
powershell -STA -ExecutionPolicy Bypass -File .\generate-logo.ps1
```

---

## License

MIT License — 자세한 내용은 [LICENSE](LICENSE)를 참고하세요.
