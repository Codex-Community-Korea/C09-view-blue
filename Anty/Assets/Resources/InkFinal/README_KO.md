# 흰개미지옥 · 최종 추가 오디오
기존 InkAudio와 함께 사용합니다. 모든 WAV는 44.1 kHz, PCM 16 bit입니다.
- Unity AudioSource의 Loop는 _Loop 두 파일만 켭니다. Countdown10은 남은 시간 10초에 한 번 시작하고 경기 종료 시 즉시 정지합니다.
- LastTwo와 FinalDuel은 같은 사건의 짧은 버전과 긴 버전입니다. 한 가지만 사용합니다. FinalDuel 동안 배경음악을 약 8 dB 낮춥니다.
- 본진 대기 0에 NoAnt를 반복하지 않습니다. 출격을 시도했을 때만 재생합니다. 침공 확정은 기존 Invasion이 우선입니다.
- Rare와 Legendary는 기존 AugmentOffer 대신 한 번만 재생합니다. 여러 카드가 뜨면 가장 높은 등급을 기준으로 합니다.
- 전환음은 원곡 위에 겹칩니다. InkMarch 시작 후 58.125초, InkRush 시작 후 118.500초에 각각 시작하고 다음 곡은 60초, 120초에 시작합니다. 곡 길이가 달라지면 전환 시점에서 각각 1.875초와 1.5초를 뺍니다.
- 미리듣기에서는 카운트다운과 심장박동을 함께 재생하고 전환음은 실제 곡에 겹쳐 들려줍니다. 환경음은 일부만 발췌했습니다.

|파일|용도|초|
|---|---|---:|
|01_Orders/Deploy.wav|확장 출격|0.223|
|01_Orders/Return.wav|방어 개미 복귀|0.424|
|01_Orders/RaidLaunch.wav|침공 출격|0.470|
|01_Orders/NoAnt.wav|대기 개미 부족|0.310|
|01_Orders/InvalidPath.wav|장애물·교차 등 경로 오류|0.270|
|02_Battle/RaidStopped.wav|침공 저지 성공|0.760|
|02_Battle/Capture.wav|적 본진 함락 성공|1.195|
|02_Battle/RivalOut.wav|다른 진영 탈락|0.910|
|02_Battle/LastTwo.wav|최후의 2인 짧은 알림|0.964|
|03_Augments/NoGold.wav|금화 부족|0.380|
|03_Augments/Reroll.wav|증강 리롤|0.440|
|03_Augments/Rare.wav|희귀 증강 등장|0.934|
|03_Augments/Legendary.wav|전설 증강 등장|1.680|
|04_Flow/MatchStart.wav|경기 시작|0.914|
|04_Flow/Pause.wav|일시정지|0.464|
|04_Flow/Resume.wav|재개|0.464|
|04_Flow/PageTurn.wav|종이 넘기기|0.550|
|04_Flow/Countdown10.wav|종료 10초 전부터 한 번 재생|10.000|
|05_Music/MarchToRush.wav|InkMarch → InkRush|2.625|
|05_Music/RushToStand.wav|InkRush → LastStand|2.250|
|05_Music/FinalDuel.wav|최후의 2인 연출 160 BPM|6.000|
|06_Ambience/Heartbeat_Loop.wav|종료 임박 심장박동 96 BPM|10.000|
|06_Ambience/PaperRoom_Loop.wav|종이 마찰 환경음|16.000|