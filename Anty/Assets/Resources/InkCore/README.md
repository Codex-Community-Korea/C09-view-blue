# 흰개미지옥 · 전장 기본팩
PNG 24장. 전체 폴더를 Unity Assets 아래 복사한다. 원본 아틀라스 분할은 필요 없다.

- Units · 위쪽을 향한 Walk_00~03을 순서대로 8~10fps 반복 재생하는 시작안. 모두 중앙 피벗, 256px 정사각형이다. 대기는 01을 사용한다.
- World · GraphPaper는 화면 비율을 유지하는 단일 배경이다. Nest 위에 Flag를 별도로 배치한다. 깃발은 파랑 1종이며 다른 진영은 별도 색상 처리와 숫자 라벨이 필요하다. Eraser, Pin, InkSpot, Tear는 장애물 외형으로 사용한다. 충돌 범위는 게임 격자에 맞춘다.
- UI · Recruit/Speed/Range는 Q/W/E, Coin은 금화 및 생산 연출, Reroll은 증강 재추첨, Target은 침공 목표, Alert는 침공 경고다. Exposed는 대기 0, Shield는 L02 흔적 보호를 뜻한다. Pen의 클릭 위치는 왼쪽 아래 펜촉에 맞춘다.
- Masks · 흰색 알파 마스크에 진영색을 입힌다. Hatch는 영토 내부에서 반복, PenStroke는 경로 방향으로 반복한다. 점선은 렌더링 단계에서 간격을 준다. Gauge는 UI Image의 Filled/Radial 360으로 잔여 길이를 표시한다.
- 스프라이트는 Sprite (2D and UI) / Single로, 반복 마스크 2종은 Texture / Repeat로 설정하는 것을 권장한다. 숫자·상태 전환·애니메이션·머티리얼·충돌은 별도 구현한다.
