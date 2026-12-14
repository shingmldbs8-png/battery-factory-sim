# 집 Windows PC 첫 세팅 (처음 한 번만)

1. Git for Windows 설치: https://git-scm.com/downloads/win (옵션은 기본값)
2. Python 3.12 설치: https://www.python.org/downloads/windows/ (첫 화면에서 "Add python.exe to PATH" 체크)
3. uv 설치 (PowerShell): `powershell -ExecutionPolicy ByPass -c "irm https://astral.sh/uv/install.ps1 | iex"`
4. Claude Code 설치 (PowerShell): `irm https://claude.ai/install.ps1 | iex` → PowerShell 새 창에서 `claude --version`으로 확인
5. Unity Hub 설치: https://unity.com/download → 로그인 → Personal 라이선스 → Installs에서 Unity 6 LTS(LTS 표시된 최신 버전) 설치
   - 모듈: 지금은 Windows Build Support만. Android Build Support(OpenJDK, SDK & NDK)와 Web Build Support는 2·3단계(07_android, 08_webgl) 때 Unity Hub → Installs → 톱니바퀴 → Add modules로 추가
6. 저장소 받기 (PowerShell)
   - `cd $HOME\Documents`
   - `git clone https://github.com/<내 GitHub 아이디>/battery-factory-sim.git`
   - `cd battery-factory-sim`
7. Python 가상환경 (`sim/requirements.txt`가 아직 없으면 건너뛰기)
   - `py -3.12 -m venv .venv`
   - `.venv\Scripts\Activate.ps1` (실행이 막히면 `Set-ExecutionPolicy -Scope CurrentUser RemoteSigned` 후 다시)
   - `pip install -r sim/requirements.txt`
8. Claude Code 실행: 저장소 폴더에서 `claude` → 브라우저로 로그인 → 폴더 신뢰(Trust) 선택. 이후 세션을 열 때마다 자동으로 git pull 됨
   - (선택) 낮에 폰에서 하던 대화를 그대로 이어받기: `claude --teleport`
9. Unity 프로젝트 만들기: Unity Hub → New project → Universal 3D 템플릿 → 위치 `battery-factory-sim\unity`, 이름 `BatteryFactory`
10. MCP for Unity 연결: Unity에서 Window > Package Manager > + > Add package from git URL → `https://github.com/CoplayDev/unity-mcp.git?path=/MCPForUnity#main` → Window > MCP for Unity > Configure All Detected Clients → Claude Code를 다시 켜고 `/mcp`로 연결 확인 (메뉴 이름은 버전에 따라 다를 수 있음, 확인 필요)
11. (나중에) Blender: https://www.blender.org 설치 → `claude mcp add blender uvx mcp-for-blender` → Blender 애드온 설치
12. (선택) 폰으로 PC 조종: 저장소 폴더에서 `claude remote-control` → 화면의 QR 코드를 폰으로 스캔
