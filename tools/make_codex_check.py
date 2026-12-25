"""Unity 에디터 없이 C# 문법과 형식을 검사할 임시 프로젝트를 만든다 (코덱스 작업용).

    py -3.15 tools/make_codex_check.py
    dotnet build .codex_check/BatteryFactory.App.Tests.csproj -v q -nologo

Unity가 만든 csproj의 참조를 빌려 쓰므로, 이 PC에서 Unity를 한 번은 열었어야 한다.
소스는 폴더째로 읽어 새 파일도 자동으로 들어간다. `.codex_check/`는 git에 올리지 않는다.
"""
import re
from pathlib import Path

ROOT = Path(__file__).resolve().parent.parent
UNITY = ROOT / "unity" / "BatteryFactory"
OUT = ROOT / ".codex_check"
# 프로젝트 이름 → 소스 폴더
PROJECTS = {
    "BatteryFactory.Sim": "Assets/Scripts/Sim",
    "BatteryFactory.App": "Assets/Scripts/App",
    "BatteryFactory.App.Tests": "Assets/Tests/EditMode/App",
}


def convert(name, folder):
    text = (UNITY / f"{name}.csproj").read_text(encoding="utf-8-sig")
    base = "..\\unity\\BatteryFactory\\"
    # 적힌 소스 목록 대신 폴더 전체를 읽는다
    text = re.sub(r"\s*<(Compile|None) Include=\"Assets\\[^>]*/>", "", text)
    text = re.sub(r"\s*<Analyzer Include=[^>]*/>", "", text)
    text = re.sub(r"<HintPath>(Library|Assets|Packages)\\", lambda m: f"<HintPath>{base}{m[1]}\\", text)
    text = text.replace("Temp\\obj\\", "obj\\").replace("Temp\\bin\\Debug\\", "bin\\")
    source = base + folder.replace("/", "\\") + "\\**\\*.cs"
    item = f'  <ItemGroup>\n    <Compile Include="{source}" />\n  </ItemGroup>\n'
    at = text.index('  <Import Project="Sdk.targets"')
    (OUT / f"{name}.csproj").write_text(text[:at] + item + text[at:], encoding="utf-8")


def main():
    OUT.mkdir(exist_ok=True)
    for name, folder in PROJECTS.items():
        convert(name, folder)
    print("만들었음:", OUT)


if __name__ == "__main__":
    main()
