정비소 메뉴 구성 / 2026-10-23

workshop-full.png : 메인 정비소
crew-full.png : 동물 성장 메뉴
gifts-full.png : 일일 선물 메뉴
equipment-full.png : 장비 교체 메뉴 (비버 / 운반 가방 선택 예시)
equipment-entry-full.png : 장비 교체를 처음 연 상태 (친구 미선택 / 도구 탭)
upgrade-full.png : 동물 성장 → 비버 선택 시 성장 상세
stage-map-full.png : 철도 지도 / 난이도 선택 버튼의 목적 화면

1440×2560 PNG. 실제 프로젝트의 아트와 WorkshopView.cs / StageSelectionView.cs의 720×1280 배치 좌표를 사용했습니다.
숫자는 초기 재료(코인 300, 목재 60, 광석 30), 레벨 1, 미수령 선물 3개, 1단계 진행 중 상태의 예시입니다.
메뉴가 닫힌 홈에는 성장/장비/선물 목록이 상시 표시되지 않습니다.
지도는 완료 기록 0개, 전체 60단계 개방, 진행 중인 1단계 선택 상태의 예시입니다.
정비소 메뉴는 메인 화면으로 돌아가며 철도 지도와 난이도 선택 버튼은 같은 지도 화면을 엽니다.

Unity 실행 캡처가 아닌 Node canvas 정적 미리보기입니다. 폰트 배치는 근사값입니다.
테스트, Play 모드, 컴파일, 빌드는 실행하지 않았습니다.

생성 도구: render.cjs (첫 인수로 @napi-rs/canvas가 있는 node_modules 절대 경로 지정)
