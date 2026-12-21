import re,sys
src=open('../menu/project/A-Velvet-Menu.dc.html',encoding='utf-8').read()
s=src
s=s.replace('<script src="./support.js"></script>','')
s=re.sub(r'<link href="https://fonts.googleapis.com[^>]*>','<style>@font-face{font-family:"Josefin Sans";font-weight:400;src:url(fonts/JosefinSans-Regular.ttf)}@font-face{font-family:"Josefin Sans";font-weight:600;src:url(fonts/JosefinSans-SemiBold.ttf)}@font-face{font-family:"Josefin Sans";font-weight:700;src:url(fonts/JosefinSans-Bold.ttf)}@font-face{font-family:Limelight;src:url(fonts/Limelight-Regular.ttf)}</style>',s)
s=re.sub(r'<script type="text/x-dc".*?</script>','',s,flags=re.S)
s=s.replace('<x-dc>','').replace('</x-dc>','').replace('<helmet>','').replace('</helmet>','')
s=s.replace('{{sceneClass}}','scene').replace('{{leaveText}}','Shuffling the deck…')
s=re.sub(r'\s+onClick="\{\{[^}]*\}\}"','',s)
# sc-if: keep the live online block, drop the soon block (or reverse)
mode=sys.argv[1] if len(sys.argv)>1 else 'live'
blocks=re.findall(r'<sc-if value="\{\{(\w+)\}\}"[^>]*>(.*?)</sc-if>',s,flags=re.S)
for name,body in blocks:
    keep = (name=='onlineLive') if mode=='live' else (name=='onlineSoon')
    s=re.sub(r'<sc-if value="\{\{'+name+r'\}\}"[^>]*>.*?</sc-if>', body if keep else '', s, count=1, flags=re.S)
extra=sys.argv[2] if len(sys.argv)>2 else ''
s=s.replace('</body>', extra+'</body>')
if '<body>' not in s:
    s='<!doctype html><html><head><meta charset="utf-8"><meta name="viewport" content="width=390"></head><body style="margin:0">'+s+'</body></html>'
open(sys.argv[3] if len(sys.argv)>3 else 'ref/page.html','w',encoding='utf-8').write(s)
