from PIL import Image, ImageDraw, ImageFont
F='/tmp/work/kcA/final/'
B=ImageFont.truetype('/usr/share/fonts/truetype/nanum/NanumSquareRoundB.ttf',30)
R=ImageFont.truetype('/usr/share/fonts/truetype/nanum/NanumSquareRoundR.ttf',24)
T=ImageFont.truetype('/usr/share/fonts/truetype/nanum/NanumSquareRoundB.ttf',40)
S=ImageFont.truetype('/usr/share/fonts/truetype/nanum/NanumSquareRoundR.ttf',24)
tiles=[
 ('A_s0_entry','입구에 들어선 첫 장면','플레이어 카메라. 서가 틈 너머로 문서 탑과 순번판(N° 0042)이 보인다'),
 ('A_s1','① 이동식 서가','플레이어 카메라. 손바퀴가 먼저 돌고 열린 통로로 달려 지난다. 폭 2 m 통로에서 부딪친다'),
 ('A_s2','② 접수 롤러 (탑 밑)','탑 속에서 내려다본 모습. 종이 띠에 실려 간다. 롤러 틈 0.9 m는 다이빙, 뚫린 구멍은 점프'),
 ('A_s3','③ 주판 다리','플레이어 카메라. 셈 지레가 칠 때마다 알이 옆으로 밀린다. 떨어지면 2.2 m 아래 바닥'),
 ('A_s4','④ 순번판 오르기','옆에서 본 모습. 숫자가 넘어갈 때 내민 칸을 밟고 4.4 m를 오른다'),
 ('A_s5','⑤ 굴림 사다리','옆에서 본 모습. 카드 서랍 벽의 사다리에 매달려 가며 벽 회랑(11 m)까지 오른다'),
 ('A_s6','⑥ 전표 운반차','플레이어 카메라. 용수철 지레가 쏘는 운반차를 잡고 14 m 허공을 건너 탑 허리로'),
 ('A_s7','⑦ 파터노스터 (탑 속)','밖에서 본 모습. 쉬지 않고 도는 칸에 타고 탑 꼭대기(17.6 m)에서 내린다'),
 ('A_s8','⑧ 기송관 세 갈래 (따라붙는 구간)','플레이어 카메라. 뒤엉킨 유리 관 셋 가운데 하나만 국왕의 방으로 간다'),
 ('A_s9_goal','국왕의 방에서 돌아본 모습','출구(22 m)에서 홀 전체가 한눈에 보인다. 지나온 장치 여덟이 모두 이 안에 있다'),
]
TW,TH,CAP=960,540,92
def sheet(items,name,title):
    rows=(len(items)+1)//2
    W=Image.new('RGB',(TW*2+30,100+rows*(TH+CAP+14)),'#f6f1e7'); d=ImageDraw.Draw(W)
    d.text((16,22),title,font=T,fill='#1f1a14')
    d.text((16,70),'3D 스케치(게임 화면이 아니다). 모양과 크기만 맞췄고, 장치의 박자 · 재질 · 조명은 아직 정하지 않았다. 흰 폰 · 검은 폰 = 두 팀.',font=S,fill='#6b6257')
    for i,(f,h,c) in enumerate(items):
        x=10+(i%2)*(TW+10); y=110+(i//2)*(TH+CAP+14)
        W.paste(Image.open(F+f+'.jpg').resize((TW,TH),Image.LANCZOS),(x,y))
        d.text((x+4,y+TH+10),h,font=B,fill='#1f1a14'); d.text((x+4,y+TH+52),c,font=R,fill='#4a433a')
    W.save(F+name,quality=88)
sheet(tiles[:6],'A_views_1.jpg','국왕 집무실 개편안 A를 지었을 때 — 장면 1 / 2 (입구 ~ ⑤)')
sheet(tiles[6:],'A_views_2.jpg','국왕 집무실 개편안 A를 지었을 때 — 장면 2 / 2 (⑥ ~ 출구)')
