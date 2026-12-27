# 원통형 그래픽 작업을 코덱스에 맡긴다 (docs/design/15_cylinder_realism.md, prompts/11_codex_cylinder_realism.md).
#   powershell -File tools/run_codex_cylinder.ps1 -Batch 1
#   powershell -File tools/run_codex_cylinder.ps1 -Batch 1 -Fix "고칠 점"
#   -Job electrode를 붙이면 전극 작업(16_electrode_realism.md, 12_codex_electrode_realism.md)을 맡긴다.
#   -Job pouch를 붙이면 파우치 라인 설비(17_pouch_line_realism.md, 13_codex_pouch_line_realism.md)를 맡긴다.
#   -Job zoom을 붙이면 파우치 확대 장면(18_pouch_zoom_realism.md, 14_codex_pouch_zoom_realism.md)을 맡긴다.
#   -Job finish를 붙이면 원통형 활성화 확대 장면(19_cylinder_finish_realism.md, 15_codex_cylinder_finish_realism.md)을 맡긴다.
#   -Job unify를 붙이면 공장 라인과 창 통일(20_line_zoom_unify.md, 16_codex_line_zoom_unify.md)을 맡긴다.
#   -Resume <세션 id>를 붙이면 지시서 없이 -Fix 내용만 같은 세션에 이어서 넘긴다.
#   -DryRun을 붙이면 실행하지 않고 넘길 내용만 확인한다.
# 지시서와 코드는 OpenAI로 전송된다. 쓰기 권한은 이 프로젝트 폴더로 제한한다.
param(
    [Parameter(Mandatory = $true)][ValidateRange(1, 4)][int]$Batch,
    [ValidateSet("cylinder", "electrode", "pouch", "zoom", "finish", "unify")][string]$Job = "cylinder",
    [string]$Fix = "",
    [string]$Resume = "",
    [switch]$DryRun
)
$ErrorActionPreference = "Stop"
$root = Split-Path -Parent $PSScriptRoot
$files = @{
    cylinder  = @("docs/design/15_cylinder_realism.md", "prompts/11_codex_cylinder_realism.md", "docs/screenshots/36_cylinder_before.png", "")
    electrode = @("docs/design/16_electrode_realism.md", "prompts/12_codex_electrode_realism.md", "docs/screenshots/41_electrode_before.png", "electrode_")
    pouch     = @("docs/design/17_pouch_line_realism.md", "prompts/13_codex_pouch_line_realism.md", "docs/screenshots/46_pouch_line_before.png", "pouch_")
    zoom      = @("docs/design/18_pouch_zoom_realism.md", "prompts/14_codex_pouch_zoom_realism.md", "docs/screenshots/52_pouch_zoom_before.png", "zoom_")
    finish    = @("docs/design/19_cylinder_finish_realism.md", "prompts/15_codex_cylinder_finish_realism.md", "docs/screenshots/55_cylinder_finish_before.png", "finish_")
    unify     = @("docs/design/20_line_zoom_unify.md", "prompts/16_codex_line_zoom_unify.md", "docs/screenshots/57_line_zoom_unify_trial.png", "unify_")
}[$Job]
$design = Get-Content -Raw -Encoding UTF8 (Join-Path $root $files[0])
$approved = -not ($design -match "상태: \*\*승인 대기\*\*")

# 앱이 새로 설치되면 폴더 이름이 바뀌므로 가장 최근 것을 찾는다
$codex = Get-ChildItem "$env:LOCALAPPDATA\OpenAI\Codex\bin\*\codex.exe" -ErrorAction SilentlyContinue |
    Sort-Object LastWriteTime -Descending | Select-Object -First 1
if ($null -eq $codex) { throw "코덱스를 찾지 못했습니다. 코덱스 앱이 설치돼 있는지 확인하세요." }

$text = Get-Content -Raw -Encoding UTF8 (Join-Path $root $files[1])
$at = [regex]::Match($text, "(?m)^---\s*$")
if (-not $at.Success) { throw "지시서에서 구분선을 찾지 못했습니다." }
$body = $text.Substring($at.Index + $at.Length).Trim()
$body += "`n`n## 이번에 할 일`n`n${Batch}묶음만 하고 멈춘다."
if ($Resume -ne "") { $body = $Fix }
elseif ($Fix -ne "") { $body += " 앞서 만든 결과에서 아래를 고친다.`n`n$Fix" }

$work = Join-Path $root ".codex_check"
New-Item -ItemType Directory -Force $work | Out-Null
$ask = Join-Path $work "ask_$($files[3])$Batch.md"
$report = Join-Path $work "report_$($files[3])$Batch.md"
[IO.File]::WriteAllText($ask, $body, (New-Object Text.UTF8Encoding $false))

Write-Output "코덱스: $($codex.FullName)"
Write-Output "넘길 내용: $ask ($($body.Length)자), 설계 승인: $approved"
if ($DryRun) { return }
if (-not $approved) { throw "설계가 아직 승인 대기입니다. $($files[0])의 상태를 먼저 바꾸세요." }

# 한글이 깨지지 않게 파일을 그대로 표준 입력으로 넘긴다
$before = Join-Path $root $files[2]
$line = "`"$($codex.FullName)`" exec -C `"$root`" -s workspace-write -i `"$before`" -o `"$report`" - < `"$ask`""
if ($Resume -ne "") { $line = "`"$($codex.FullName)`" exec -C `"$root`" -s workspace-write -o `"$report`" resume $Resume - < `"$ask`"" }
cmd /d /c "`"$line`""
if ($LASTEXITCODE -ne 0) { throw "코덱스가 오류로 끝났습니다 (코드 $LASTEXITCODE)." }
Write-Output "보고서: $report"
