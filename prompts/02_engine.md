PROGRESS.md, CLAUDE.md, docs/design/(승인된 설계), docs/api.md를 읽고 Python 시뮬레이션 엔진을 만들어줘. 클라우드에서 실행·테스트까지 끝낼 수 있는 단계야.

1. 구조: `sim/app.py`(FastAPI), `sim/core/`(CellState, CellDesign 데이터클래스, ProcessStep 인터페이스), `sim/process/`(공정 모듈), `sim/perf/pybamm_model.py`, `sim/data/presets.json`, `sim/requirements.txt`, `tests/`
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
4. API (`docs/api.md` 스키마 그대로)
   - `GET /presets`: 초급용 추천 조건 세트
   - `POST /simulate`: 전체 조건 → 공정별 결과 + 최종 성능 + confidence
   - `POST /preview`: 조건 하나 변경 → 영향받는 지표의 ↑↓→와 영향 크기 순위 (PyBaMM 호출 없이 빠르게)
   - `POST /compare`: 조건 세트 2개 비교
   - `GET /content/{process}?level=beginner|intermediate|advanced`
5. 단위 테스트(pytest): 공정 모듈마다 방향표 검증 (예: 압연 압력↑ → 공극률↓, Wh/L↑, 2C 용량유지율↓ / 코팅 로딩↑ → 용량↑, 고율 특성↓ / 정렬 공차↑ → 단락 리스크↑ / 진공 건조 시간↑ → 잔류 수분↓) + API 테스트 + `/simulate` 응답 시간 측정
6. 테스트 결과를 표로 보여주고 PROGRESS.md 갱신 → 커밋·푸시
