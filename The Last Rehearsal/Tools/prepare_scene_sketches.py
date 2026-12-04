"""将用户七张场景草图整理为 1920x1080 PNG；原图只读。
重新生成：bundled-python Tools/prepare_scene_sketches.py
"""
from pathlib import Path
from PIL import Image, ImageOps, ImageDraw
import json, re, uuid

ROOT = Path(__file__).resolve().parents[1]
SOURCE = Path('D:/微信聊天记录/xwechat_files/wxid_yt5b381jait322_9d97/temp/RWTemp/2026-12/51424b1ca4cace4b07c4b46062e5839b')
# (source, scene suffix, content crop bounds). 去工具栏/相邻场景，保留本场景注释。
ITEMS = [
 ('0631b8d262cb0153aab8df5a34aa024d.jpg', '01_StageWide', (100,135,1010,495)),
 ('877c2accd6c18b0ea9449562f59dabb9.jpg', '02_Mirror', (65,195,1530,810)),
 ('9ecfc2abf67b006efb040986c4d5baa5.jpg', '03_Script', (95,20,770,335)),
 ('29ca8f63997bf2125ff9d45fd104fe7e.jpg', '04_Metronome', (110,25,1020,380)),
 ('eb34d65d3888d015046b5365262414f2.jpg', '05_Recording', (75,10,945,325)),
 ('43b8d6ed06b88d8aa70cb306084e25a0.jpg', '06_Lighting', (345,25,1150,520)),
 ('cf056f13b5bbb6ed7864bdc0e59cc1fa.jpg', '07_StageClose', (410,20,1430,420)),
]
OUT = ROOT / 'Assets/_Project/Art/Backgrounds'
template = (OUT / 'ART_BG_Backstage.png.meta').read_text(encoding='utf-8-sig')
records = []
contact = Image.new('RGB', (960, 4*294), '#dddddd')
draw = ImageDraw.Draw(contact)
for i,(filename,suffix,box) in enumerate(ITEMS):
    src = ImageOps.exif_transpose(Image.open(SOURCE / filename)).convert('RGB')
    crop = src.crop(box)
    # 标准 16:9，不拉伸，不靠强行 cover 丢失标注；四边保留最少 48 px。
    scaled = ImageOps.contain(crop, (1824,984), Image.Resampling.LANCZOS)
    canvas = Image.new('RGB', (1920,1080), 'white')
    offset = ((1920-scaled.width)//2, (1080-scaled.height)//2)
    canvas.paste(scaled,offset)
    path = OUT / ('ART_BG_Sketch_' + suffix + '.png')
    canvas.save(path,optimize=True)
    meta = path.with_suffix('.png.meta')
    if not meta.exists():
        content = re.sub(r'^guid: \w+', 'guid: '+uuid.uuid4().hex, template, count=1, flags=re.M)
        content = content.replace('textureCompression: 1','textureCompression: 0')
        meta.write_text(content,encoding='utf-8')
    guid = re.search(r'^guid: (\w+)',meta.read_text(),re.M)[1]
    scene = ROOT / 'Assets/_Project/Scenes' / ('SCN_'+suffix+'.unity')
    text = scene.read_text(encoding='utf-8-sig')
    text, n = re.subn(r'm_Sprite: \{fileID: 21300000, guid: \w+, type: 3\}',
                     'm_Sprite: {fileID: 21300000, guid: '+guid+', type: 3}',text)
    assert n == 1, (scene,n)
    scene.write_text(text,encoding='utf-8')
    records.append(dict(scene=scene.relative_to(ROOT).as_posix(), source=filename,
                        originalSize=list(src.size), crop=list(box),
                        output=path.relative_to(ROOT).as_posix(), size=[1920,1080], guid=guid))
    x,y=(i%2)*480,(i//2)*294
    contact.paste(canvas.resize((480,270),Image.Resampling.LANCZOS),(x,y+24))
    draw.text((x+8,y+6), suffix, fill='black')
(ROOT/'Docs/Previews/SevenSceneSketches.jpg').parent.mkdir(parents=True,exist_ok=True)
contact.save(ROOT/'Docs/Previews/SevenSceneSketches.jpg',quality=93)
(ROOT/'Docs/七场景草图裁剪记录.json').write_text(json.dumps(records,ensure_ascii=False,indent=2),encoding='utf-8')
print('Processed',len(records),'images; scene sprite references updated.')

