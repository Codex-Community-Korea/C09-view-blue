# 흰개미지옥 · InkAudio
44.1 kHz PCM 16 bit WAV. 신규 단발 효과음과 이동·필기는 모노, 기존 4종과 결과 음악 및 메뉴는 스테레오.
Unity AudioSource에서 _Loop만 Loop 활성화. 필기는 움직일 때만 재생하고 정지 시 40 ms 페이드아웃. 속도별 두 소리는 80 ms 교차 전환. 발소리는 군집당 하나만 작게 재생.
침공 확정 시 한 번만 Invasion 재생. 대기 개미가 0이라는 이유만으로 재생하지 않기. 경고 중 음악은 약 5 dB 낮추기. 금화는 100 ms 내 묶어 세 버전 중 하나만 재생.
결과 진입 시 경기 음악을 0.3초에 걸쳐 줄이며 결과 징글을 한 번 재생. 기존 파일을 쓰는 경우 05_Original 중복 등록 주의.

|경로|용도|길이(초)|
|---|---|---:|
|01_Draw/PenDown.wav|펜 착지|0.095|
|01_Draw/PenSlow_Loop.wav|저속 필기|3.000|
|01_Draw/PenFast_Loop.wav|고속 필기|3.000|
|01_Draw/CloseLoop.wav|폐곡선 연결|0.333|
|01_Draw/Cancel.wav|경로 취소|0.290|
|01_Draw/Limit.wav|길이 초과|0.254|
|01_Draw/Danger.wav|경로 위험|0.300|
|02_Battle/Feet_Loop.wav|개미 무리 이동|2.000|
|02_Battle/AntLost.wav|개미 사망|0.330|
|02_Battle/Invasion.wav|본진 침공 확정|0.880|
|02_Battle/BaseHit.wav|본진 피격|0.460|
|02_Battle/BaseFall.wav|본진 함락|1.650|
|02_Battle/ShieldBlock.wav|경로 방어 1회 소모|0.810|
|03_Reward/Coin1.wav|금화 획득 변형 1|0.331|
|03_Reward/Coin2.wav|금화 획득 변형 2|0.331|
|03_Reward/Coin3.wav|금화 획득 변형 3|0.331|
|03_Reward/AugmentOffer.wav|증강 선택지 등장|0.760|
|04_UI/Hover.wav|버튼 호버|0.084|
|04_UI/Click.wav|버튼 클릭|0.110|
|04_UI/Back.wav|뒤로 가기|0.210|
|05_Original/Claim.wav|점령 완료|1.000|
|05_Original/Cut.wav|경로 절단|1.000|
|05_Original/Upgrade.wav|강화 구매|1.000|
|05_Original/Augment.wav|증강 선택|1.000|
|06_Results/Victory.wav|승리|3.425|
|06_Results/Defeat.wav|패배|4.440|
|06_Results/Draw.wav|무승부|3.845|
|07_Menu/InkMenu_Loop.wav|메인 메뉴 96 BPM|40.000|