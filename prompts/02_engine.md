PROGRESS.md, CLAUDE.md, docs/design/(승인된 설계), docs/api.md를 읽고 Python 시뮬레이션 엔진을 만들어줘. 클라우드에서 실행·테스트까지 끝낼 수 있는 단계야. 이번 단계는 **파우치**만. 단, 형식(각형·원통형)을 나중에 모듈로 붙일 수 있게 `cell_type`별 체인 구조로 만든다. Python은 기준 구현이고 게임은 Unity 내장 엔진으로 오프라인 동작한다는 점(03_structure 3.0)을 지켜줘.

1. 구조: `sim/app.py`(FastAPI, 개발용), `sim/core/`(CellState, CellDesign 데이터클래스, ProcessStep 인터페이스, 형식별 ProcessChain), `sim/process/`(공정 모듈), `sim/perf/pybamm_model.py`, `sim/perf/table.py`(계산표 읽기·보간), `sim/data/steps.json`(입력 사양·방향표·계수 — Python과 C#이 같이 읽음), `sim/data/presets.json`, `sim/tools/`(build_tables.py, export_golden.py, sync_unity_data.py), `sim/requirements.txt`, `tests/`
2. 공정 모듈 (양극·음극은 같은 모듈을 극성 파라미터로 재사용). 모듈마다 입력 조건, 출력 물성, 방향표, 난이도별 설명, 불량 리스크를 갖춘다
   - 믹싱: 고형분(%), 활물질·도전재·바인더 비율, 믹싱 시간·속도 → 슬러리 점도 경향, 분산도 지수, 응집 리스크
   - 코팅·건조: 목표 로딩(mg/cm²), 코팅 속도, 건조 온도 → 로딩·두께, 폭·길이 방향 편차, 바인더 마이그레이션 리스크, 크랙 리스크
   - RS: 압연 압력 또는 목표 밀도(g/cc) → 두께, 공극률, 입자 깨짐 리스크 / 슬리팅 → 버(burr) 리스크
   - N·D: 노칭 방식(레이저·금형), 진공 건조 온도·시간 → 버·분진 리스크, 잔류 수분 경향
   - 라미·스택 / AZS: 적층 수, 정렬 공차, 히트프레스 온도·압력 → 오버행 마진, 정렬 불량·단락 리스크, 접착력 경향
   - PKG: 실링 온도·시간, 파우치 규격 → 실링 강도 경향, 누액 리스크, 셀 외형 치수
   - 주액·활성화: 전해액량(g/Ah), 함침 시간, 포메이션 C-rate·컷오프 전압·온도, 에이징 기간 → 함침도, 초기 효율(ICE), SEI 형성 경향, 가스량 경향
3. 성능 모델: CellDesign(전극 두께, 공극률, 활물질 비율, 입자 크기, 전극 면적, 적층 수)을 PyBaMM `Chen2020` 파라미터에 매핑 → SPMe로 0.2C·1C·2C 방전 곡선, 용량(Ah), 에너지(Wh), 에너지밀도(Wh/kg·Wh/L 추정), 내부저항 경향. 수명은 SEI 모델로 간단한 사이클 경향만(느리면 사전 계산)
   - 매핑 식과 근거는 `docs/models.md`, 출처는 `content/sources.json`
   - **사전 계산표**: `tools/build_tables.py`로 단위 면적 기준 격자(04_detail 계산표 설계) × 0.2C·1C·2C를 계산해 `sim/data/tables/`에 저장(커밋). 격자 사이 검증점 30개로 보간 오차를 재서 meta.json에 기록 (기준: 용량 2%, 전압 평균 20mV). 계산 시간이 너무 길면 격자를 줄이고 이유를 보고
   - `PerformanceModel`은 `mode="direct"`(PyBaMM 직접)와 `mode="table"`(보간) 둘 다 지원. 앱과 같은 결과를 내는 건 table 모드
4. API (`docs/api.md` 스키마 그대로)
   - `GET /presets`: 초급용 추천 조건 세트
   - `POST /simulate`: 전체 조건 → 공정별 결과 + 최종 성능 + confidence
   - `POST /preview`: 조건 하나 변경 → 영향받는 지표의 ↑↓→와 영향 크기 순위 (PyBaMM 호출 없이 빠르게)
   - `POST /compare`: 조건 세트 2개 비교
   - `GET /content/{process}?level=beginner|intermediate|advanced`
5. 골든 벡터: `tools/export_golden.py`로 무작위 조건 50세트 이상의 공정 출력·CellDesign·성능(table 모드)을 `sim/data/golden/golden_vectors.json`에 저장 (C# 이식 검증용)
6. 단위 테스트(pytest): 공정 모듈마다 방향표 검증 (예: 압연 압력↑ → 공극률↓, Wh/L↑, 2C 용량유지율↓ / 코팅 로딩↑ → 용량↑, 고율 특성↓ / 정렬 공차↑ → 단락 리스크↑ / 진공 건조 시간↑ → 잔류 수분↓) + API 테스트 + `/simulate` 응답 시간 측정
   + 계산표 보간 테스트(격자점 일치, 단조성, 범위 밖 클램프) + IT-8(보간 vs 직접 계산 오차)
7. 테스트 결과를 표로 보여주고 PROGRESS.md 갱신 → 커밋·푸시
