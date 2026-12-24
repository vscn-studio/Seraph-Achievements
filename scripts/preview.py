from PIL import Image,ImageDraw,ImageFont
from pathlib import Path
root=Path(__file__).resolve().parents[1]
entries=[x.split('|') for x in (root/'src/achievements.txt').read_text('utf8').splitlines() if '|' in x]
folder=root/'assets/vssamod/textures/gui/achievements'
small=Image.new('RGB',(720,60*((len(entries)+11)//12)),(47,42,37))
font=ImageFont.truetype('C:/Windows/Fonts/msyh.ttc',14)
for i,f in enumerate(entries):
    art=Image.open(folder/(f[0]+'.png')).convert('RGBA')
    small.paste(art,(i%12*60+6,i//12*60+6),art)
(root/'artifacts').mkdir(exist_ok=True)
small.save(root/'artifacts/achievement-art-preview.png')
for page in range((len(entries)+47)//48):
    group=entries[page*48:(page+1)*48]
    sheet=Image.new('RGB',(8*160,((len(group)+7)//8)*132),(47,42,37));draw=ImageDraw.Draw(sheet)
    for i,f in enumerate(group):
        x,y=i%8*160,i//8*132
        art=Image.open(folder/(f[0]+'.png')).convert('RGBA').resize((96,96),Image.NEAREST)
        sheet.paste(art,(x+32,y+1),art)
        draw.text((x+80,y+99),f[3],font=font,fill='#ecdfc8',anchor='mt')
        label=f[0]
        if len(label)>23:label=label[:21]+'...'
        draw.text((x+80,y+117),label,font=ImageFont.truetype('C:/Windows/Fonts/consola.ttf',11),fill='#bcaf95',anchor='mt')
    sheet.save(root/f'artifacts/achievement-art-labeled-{page+1}.png')
print(len(entries),'transparent icons previewed with titles')
