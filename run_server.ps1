# Python 개발 서버(결과 대조용) 실행: http://localhost:8000
# 처음 한 번: py -3.12 -m venv .venv ; .\.venv\Scripts\pip install -r sim\requirements.txt
$ErrorActionPreference = "Stop"
Set-Location $PSScriptRoot
if (-not (Test-Path ".venv\Scripts\python.exe")) {
    Write-Host ".venv가 없습니다. Python 3.12로 가상환경을 만들고 sim\requirements.txt를 설치하세요." -ForegroundColor Yellow
    exit 1
}
& ".venv\Scripts\python.exe" -m uvicorn sim.app:app --port 8000 --reload
