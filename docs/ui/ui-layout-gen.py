# Rule-driven pages for any platform. Inputs: canvas, safe insets, rounding step. Everything else derives.
import html
import json
import math
import os
import sys
from pathlib import Path

E = html.escape
data_path = os.environ.get("BALE_MOCK_DATA")
data_file = Path(data_path).expanduser().resolve() if data_path else None
data = json.loads(data_file.read_text(encoding="utf-8")) if data_file else {}


def sample(key, placeholder):
    return data.get(key, placeholder)


def art_uri(path):
    return (data_file.parent / path).as_uri()


def artwork(path, style, classes="", label=""):
    attrs = f"class='{classes}' style='{style}"
    if path:
        return f"<img {attrs}' src='{E(art_uri(path))}' alt='{E(label)}'>"
    return f"<div {attrs};background:#36383d'>{E(label)}</div>"


def sample_cards(key, count):
    return sample(key, [{"title": f"Title {i+1}"} for i in range(count)])


PLAT={'xbox':(960,540,48,27,0.5),'tvos':(1920,1080,80,60,1),'roku':(1920,1080,96,54,3)}
name = sys.argv[1] if len(sys.argv) > 1 else "xbox"
W,H,SX,SY,STEP = PLAT[name]
MODE = sys.argv[2] if len(sys.argv) > 2 else "peek"
PEEK = MODE in ("peek", "cut", "safe")
u=H/270; fl=lambda v: math.floor(v/STEP)*STEP; sn=lambda v: math.floor(v/u)*u
SL,SR,T,B=SX,W-SX,SY,H-SY
FOCUS=float(fl(3*u))
L,R=SL+FOCUS,SR-FOCUS
G_S,G_M,G_L=fl(4*u),fl(8*u),fl(12*u)
TXT={'cap':(fl(5*u),fl(8*u)),'body':(fl(6*u),fl(8*u)),'head':(fl(8*u),fl(10*u))}
BTN_H=fl(20*u); TAB_H=fl(14*u); BAR_H=fl(14*u)
RAD=fl(6*u); POSTER_RAD=fl(3*u); RING_OFF=fl(2*u); RING_W=fl(u)
PROGRESS_TINT='#c9ccd2'

# Accent (ui-spec §2.2 "Accent", draft 12-04): the server's branding.accent_color, derived per use so it always reads.
ACCENT_DEFAULT='#2bb3e8'; SURFACES=('#0c0d10','#1c1e23','#1b1d22')
def _hex(c):
    c=c.strip().lower()
    if len(c)==4 and c[0]=='#' and all(ch in '0123456789abcdef' for ch in c[1:]): return '#'+''.join(ch*2 for ch in c[1:])
    return c if len(c)==7 and c[0]=='#' and all(ch in '0123456789abcdef' for ch in c[1:]) else None
def _rgb(h): return [int(h[i:i+2],16) for i in (1,3,5)]
def _to(r): return '#'+''.join(f'{max(0,min(255,round(v))):02x}' for v in r)
def luminance(h):
    f=lambda c: c/12.92 if c<=0.04045 else ((c+0.055)/1.055)**2.4
    r,g,b=(f(v/255) for v in _rgb(h)); return .2126*r+.7152*g+.0722*b
def contrast(a,b):
    x,y=sorted((luminance(a),luminance(b)),reverse=True); return (x+.05)/(y+.05)
def mix(a,b,t): return _to([x+(y-x)*t for x,y in zip(_rgb(a),_rgb(b))])
def accent_set(stored):
    base=_hex(stored or '') or ACCENT_DEFAULT
    grounds=list(SURFACES)+[mix(s,base,.2) for s in SURFACES]      # every surface, and the accent tint over each
    def lighten(need):
        for k in range(21):
            c=mix(base,'#ffffff',k/20)
            if all(contrast(c,g)>=need for g in grounds): return c
        return '#ffffff'
    mark=lighten(3)                                                  # solid accent fills use the mark colour
    w,d=contrast('#ffffff',mark),contrast('#141417',mark)
    ink='#ffffff' if w>=d else '#141417'
    if max(w,d)<4.5: ink='#000000'
    import colorsys
    h_,s_,v_=colorsys.rgb_to_hsv(*(x/255 for x in _rgb(base)))
    back=_to([x*255 for x in colorsys.hsv_to_rgb(h_,min(s_,.7),min(max(v_,.45),.8))])
    back=next(c for c in (mix(back,SURFACES[0],k/20) for k in range(21)) if contrast('#ffffff',c)>=4.5)   # then darken until white text reads
    return {'base':base,'text':lighten(4.5),'mark':mark,'tint':f'rgba({",".join(map(str,_rgb(base)))},.2)','ink':ink,'backdrop':back}
ACC=accent_set(os.environ.get('BALE_ACCENT',ACCENT_DEFAULT))
MENU_W=fl(128*u); BADGE_FS=fl(4*u)
MINW={'poster':float(os.environ.get('POSTER_MIN','44'))*u,'land':96*u,'cast':44*u}
CALENDAR_MIN=72*u
BAND=os.environ.get('HOME_BAND','empty'); BADGES=os.environ.get('BADGES','all'); BSTYLE=os.environ.get('BSTYLE','pill'); FLOOR=os.environ.get('FLOOR','')=='1'; SYN=int(os.environ.get('SYN','2')); PILLFS=float(os.environ.get('PILLFS','0')); TAG=os.environ.get('TAG','')      # minimum card widths: counts derive from these
def fit(minw):
    n=int((R-L+G_M)//(fl(minw)+G_M)); w=fl((R-L-(n-1)*G_M)/n); used=n*w+(n-1)*G_M; e=fl((R-L-used)/2)
    return n,w,[L+e+i*(w+G_M) for i in range(n)]
def rows():
    n,pw,_=fit(MINW['poster']); ph=fl(pw*1.5)
    n2,lw,_=fit(MINW['land']); lh=fl(lw*9/16)
    n3,cw,_=fit(MINW['cast']); cp=fl(sn(cw))
    return {'poster':TXT['head'][1]+G_M+ph+G_S+TXT['body'][1],
            'land':TXT['head'][1]+G_M+lh+G_S+TXT['body'][1],
            'episodes':TAB_H+G_M+lh+G_S+TXT['body'][1],
            'cast':TXT['head'][1]+G_M+cp+G_S+TXT['body'][1]+TXT['cap'][1]}
LINE=B-max(rows().values())
BACKDROP_LEFT=L+fl((R-L)/4)
BACKDROP_WIDTH=W-BACKDROP_LEFT
BACKDROP_BOTTOM=LINE+4*G_M
def infobox():
    y=LINE-G_L; ib={}
    ib['buttons']=(y-BTN_H,y); y-=BTN_H+G_M
    ib['details']=(y-TXT['body'][1],y); y-=TXT['body'][1]+G_S
    ib['syn']=(y-SYN*TXT['body'][1],y); y-=SYN*TXT['body'][1]+G_S
    ib['meta']=(y-TXT['body'][1],y); y-=TXT['body'][1]+G_M
    top=max(T+BAR_H+G_M, y-40*u); top=y-fl(sn(y-top))       # logo slot: clears the top bar on every page, max 40u
    ib['logo']=(top,y); return ib
IB=infobox()
S=1920/W
FONTS=Path(__file__).resolve().parents[2]/'src'/'Bale.Xbox'/'Assets'/'Fonts'
# Card badges, ui-spec §2.3 rule 5 (web preset Classic at the 185-unit reference poster, × card width ÷ 185).
# Plus Jakarta Sans metrics (font units; Bale.Core CardOverlayMetrics, checked against the font by a test):
JAKARTA_UPM, JAKARTA_ASC, JAKARTA_DESC, JAKARTA_CAP = 1000, 1038, 222, 745
def badge_metrics(card_w):
    k=card_w/185; f=10*k
    return dict(f=f, pad_b=2*k, pad_i=8*k, border=0.5, gap=4*k, inset=8*k, h=f+2*(2*k+0.5),
                # "caps centred": the normal line box (ascent + descent) is pulled into the font-size-tall text box
                # so the capitals' middle sits on the box's middle (same margins as the app).
                mt=f*(0.5-(JAKARTA_ASC-JAKARTA_CAP/2)/JAKARTA_UPM),
                lh=f*(JAKARTA_ASC+JAKARTA_DESC)/JAKARTA_UPM)
def badge(t, m):
    mb=m['f']-m['lh']-m['mt']
    return (f"<div style='height:{m['h']}px;padding:{m['pad_b']}px {m['pad_i']}px;border-radius:{m['h']/2}px;"
            f"background:rgba(0,0,0,.6);border:{m['border']}px solid rgba(255,255,255,.15);box-sizing:border-box;"
            f"font-family:\"Plus Jakarta Sans\";font-size:{m['f']}px;font-weight:600;letter-spacing:.025em;color:#fff;"
            f"text-transform:uppercase'><div style='height:{m['f']}px;overflow:visible'><div style='line-height:{m['lh']}px;"
            f"margin:{m['mt']}px 0 {mb}px;white-space:nowrap'>{t}</div></div></div>")
def badges(o, x, y, w, h, top, bot):
    m=badge_metrics(w)
    o.append(f"<div class=a style='left:{x+m['inset']}px;top:{y+m['inset']}px;display:flex;flex-direction:column;gap:{m['gap']}px;align-items:flex-start'>{''.join(badge(t,m) for t in top)}</div>")
    if bot: o.append(f"<div class=a style='left:{x+m['inset']}px;top:{y+h-m['inset']-m['h']}px'>{badge(bot,m)}</div>")
def css():
    font = data.get("font")
    font_face = (f'@font-face{{font-family:Inter;src:url("{art_uri(font)}")}}' if font
                 else f'@font-face{{font-family:Inter;src:url("{(FONTS / "InterVariable.ttf").as_uri()}")}}')
    font_face += f'@font-face{{font-family:"Plus Jakarta Sans";src:url("{(FONTS / "PlusJakartaSans.ttf").as_uri()}")}}'
    return f"""{font_face}*{{margin:0;padding:0;box-sizing:border-box}}body{{width:1920px;height:1080px;overflow:hidden;background:#0c0d10;font-family:Inter,system-ui,sans-serif}}#c{{position:absolute;left:0;top:0;width:{W}px;height:{H}px;transform:scale({S});transform-origin:0 0;overflow:hidden;color:#fff}}.a{{position:absolute}}.row{{position:absolute;display:flex;gap:{G_S}px;align-items:center}}
.btn{{height:{BTN_H}px;border-radius:{BTN_H/2}px;padding:0 {8*u}px;display:flex;align-items:center;gap:{G_S}px;font-size:{TXT['body'][0]}px;font-weight:600;background:rgba(255,255,255,.06);white-space:nowrap}}.btn.p{{background:#fff;color:#111}}.btn.ic{{width:{BTN_H}px;padding:0;justify-content:center}}
.ring{{outline:{RING_W}px solid #fff;outline-offset:{RING_OFF}px}}.t{{font-size:{TXT['body'][0]}px;line-height:{TXT['body'][1]}px}}.cap{{font-size:{TXT['cap'][0]}px;line-height:{TXT['cap'][1]}px;color:#8a8e96}}.h{{font-size:{TXT['head'][0]}px;line-height:{TXT['head'][1]}px;font-weight:600}}"""
SVG={'play':"<path d='M7 4.5v15l12-7.5z' fill='currentColor'/>",'restart':"<path d='M12 5a7 7 0 1 1-6.6 4.7' fill='none' stroke='currentColor' stroke-width='2' stroke-linecap='round'/><path d='M4 4v6h6' fill='none' stroke='currentColor' stroke-width='2' stroke-linecap='round' stroke-linejoin='round'/>",'trailer':"<rect x='3' y='6' width='13' height='12' rx='2' fill='none' stroke='currentColor' stroke-width='2'/><path d='M16 10l5-3v10l-5-3z' fill='currentColor'/>",'plus':"<path d='M12 5v14M5 12h14' stroke='currentColor' stroke-width='2.2' stroke-linecap='round'/>",'more':"<circle cx='5' cy='12' r='2' fill='currentColor'/><circle cx='12' cy='12' r='2' fill='currentColor'/><circle cx='19' cy='12' r='2' fill='currentColor'/>",'check':"<path d='M5 12.5l4.5 4.5L19 7.5' fill='none' stroke='currentColor' stroke-width='2.4' stroke-linecap='round' stroke-linejoin='round'/>"}
ico=lambda n,s=None: f"<svg width='{s or 8*u}' height='{s or 8*u}' viewBox='0 0 24 24' style='flex:none'>{SVG[n]}</svg>"
DOT=" &nbsp;·&nbsp; "
def backdrop(o, item):
    width = R-L
    middle, clear = (L+fl(width*part/4) for part in (2, 3))
    o.append(artwork(item.get("backdrop"), f"right:0;top:0;width:{BACKDROP_WIDTH}px;height:{BACKDROP_BOTTOM}px;object-fit:cover;object-position:right top", "a"))
    o.append(f"<div class=a style='inset:0;background:linear-gradient(90deg,#0c0d10 {BACKDROP_LEFT}px,rgba(12,13,16,.6) {middle}px,rgba(12,13,16,0) {clear}px)'></div>")
    o.append(f"<div class=a style='inset:0;background:linear-gradient(180deg,rgba(12,13,16,0) {IB['details'][0]}px,rgba(12,13,16,.85) {LINE}px,#0c0d10 {BACKDROP_BOTTOM}px)'></div>")
def topbar(o,sel):
    o.append(f"<div class='a' style='left:{L}px;top:{T}px;height:{BAR_H}px;line-height:{BAR_H}px;font-size:{TXT['body'][0]}px;font-weight:700;letter-spacing:{2*u}px'>BALE</div>")
    tabs="".join(f"<div class=t style='height:{BAR_H}px;line-height:{BAR_H}px;padding:0 {6*u}px;border-radius:{BAR_H/2}px;{'background:rgba(255,255,255,.14);font-weight:600' if t==sel else 'color:#d6d6d6'}'>{t}</div>" for t in ['Home','Movies','Series','For You','Calendar'])
    o.append(f"<div class=row style='left:{W/2}px;top:{T}px;transform:translateX(-50%);gap:{G_S}px'>{tabs}</div>")
    o.append(f"<div class=a style='left:{R-BAR_H}px;top:{T}px;width:{BAR_H}px;height:{BAR_H}px;border-radius:50%;background:#c77d3a;font-size:{TXT['body'][0]}px;font-weight:700;text-align:center;line-height:{BAR_H}px'>B</div>")
def info(o, item, buttons=None, focus=None):
    top, bottom = IB["logo"]
    max_width = (R-L)*.4
    image = item.get("logo")
    size = f"max-width:{max_width}px" if image else f"width:{max_width}px;display:grid;place-items:center"
    o.append(artwork(image, f"left:{L}px;top:{top}px;{size};height:{bottom-top}px;object-fit:contain;object-position:left bottom;font-size:{12*u}px", "a", item["title"]))
    meta = DOT.join(map(E, item["meta"]))
    syn = item["synopsis"]
    details = E(item["credits"]) + DOT + f"<span style='color:#c8ccd2'>{DOT.join(map(E, item['details']))}</span>"
    o.append(f"<div class='a t' style='left:{L}px;top:{IB['meta'][0]}px;color:#d6d6d6;white-space:nowrap'>{meta}</div>")
    o.append(f"<div class='a t' style='left:{L}px;top:{IB['syn'][0]}px;width:{fl((R-L)/2)}px;color:#fff;display:-webkit-box;-webkit-line-clamp:{SYN};-webkit-box-orient:vertical;overflow:hidden'>{E(syn)}</div>")
    o.append(f"<div class='a t' style='left:{L}px;top:{IB['details'][0]}px;color:#8a8e96;white-space:nowrap'>{details}</div>")
    if buttons:
        bs=""
        for i,(k,l,ic,sub,prog) in enumerate(buttons):
            edge=f"{prog*100:g}%"
            tint=f" style='background-image:linear-gradient(to right,{PROGRESS_TINT} {edge},#fff {edge})'" if k=='p' and prog else ""
            bs+=f"<div class='btn {k}{' ic' if not l else ''}{' ring' if focus==i else ''}'{tint}>{ico(ic)}{f'<span>{E(l)}</span>' if l else ''}{f'<span style=font-weight:500;color:#555>{E(sub)}</span>' if sub else ''}</div>"
        o.append(f"<div class=row style='left:{L}px;top:{IB['buttons'][0]}px'>{bs}</div>")
# Edge fade (ui-spec §2.3 rule 4): one fixed mask per scrolling row or grid, opaque inside the safe area (focus rings end on
# the safe lines), linear to 0 across the margin to every screen edge, the same on all four sides. EdgeFadeMaskTests mirror
# these numbers.
def edge_fade():
    return {'row': {'start': [SL, 0], 'end': [SR, W]},   # [opaque, clear] in canvas px
            'grid': {'start': [T, 0], 'end': [B, H]}}
def row_mask():
    # The row's layer spans the canvas, so the stops are canvas positions; the cards move under it.
    m={'peek':f"linear-gradient(90deg,rgba(0,0,0,0) 0,#000 {SL}px,#000 {SR}px,rgba(0,0,0,0) {W}px)",'cut':"none",
       'safe':f"linear-gradient(90deg,rgba(0,0,0,0) {SL}px,#000 {SL}px,#000 {SR}px,rgba(0,0,0,0) {SR}px)"}.get(MODE,"none")
    return f"-webkit-mask-image:{m};"
def grid_mask():
    # The grid's layer spans the canvas too: opaque from the safe top line to the safe bottom line, linear to 0 at both edges.
    return f"-webkit-mask-image:linear-gradient(180deg,rgba(0,0,0,0) 0,#000 {T}px,#000 {B}px,rgba(0,0,0,0) {H}px);"
def masked(o, parts, mask):
    o.append(f"<div class=a style='left:0;top:0;width:{W}px;height:{H}px;{mask}'>{''.join(parts)}</div>")

def cards(o,kind,heading,items,y,focus=None,prog=None,checks=(),numbered=False,remaining=None,scroll=0):
    # `scroll` whole pitches: the row has moved left, so the card before the first slot shows in the left margin.
    n,w,xs=fit(MINW[kind]); h=fl(w*1.5) if kind=='poster' else fl(w*9/16); pitch=w+G_M
    if heading: o.append(f"<div class='a h' style='left:{L}px;top:{y}px'>{E(heading)}</div>"); y+=TXT['head'][1]+G_M
    def caption(i):
        text = E(items[i % len(items)]["title"])
        if numbered:
            return f"<b style=color:#8a8e96>{i+1}</b>&nbsp; {text}"
        if remaining and i == 0:
            return f"{text} <span style=color:#8a8e96>· {E(remaining)}</span>"
        return text

    row=o; o=[]
    slots=range(-1 if PEEK and scroll else 0, n+1 if PEEK and len(items)>n+scroll else n)  # the next card sits in its slot past the content edge
    for j in slots:
        i=j+scroll; x=xs[0]+j*pitch; im=items[i % len(items)].get("image")
        o.append(f"{artwork(im, f"left:{x}px;top:{y}px;width:{w}px;height:{h}px;border-radius:{RAD if kind!='poster' else POSTER_RAD}px;object-fit:cover", f"a{' ring' if focus==j else ''}")}")
        if kind=='poster' and BADGES!='none' and (BADGES=='all' or focus==j):
            top,bot=PB[i%len(PB)]; top=list(map(E, top)); bot=E(bot); ch=6*u; fs=BADGE_FS; ins=2*u
            if FLOOR: fs=TXT['cap'][0]; ch=7*u           # readability floor: badge text never below the caption token (5u)
            if BSTYLE=='pill':                  # the server's card-overlays look, drawn as ui-spec §2.3 rule 5 says
                badges(o, x, y, w, h, top, bot)
                continue_badges=True
            elif BSTYLE=='minimal' and not FLOOR:  # bare text with only a soft shadow
                sh="text-shadow:0 1px 2px rgba(0,0,0,.6);font-size:%spx;font-weight:800;letter-spacing:.5px;color:#fff;line-height:%spx"%(fs,ch)
                o.append(f"<div class=a style='left:{x+ins}px;top:{y+ins}px;display:flex;gap:{3*u}px;{sh}'>{''.join(f'<span>{t}</span>' for t in top)}</div>")
                if bot: o.append(f"<div class=a style='left:{x+ins}px;top:{y+h-ins-ch}px;{sh}'>{bot}</div>")
                continue_badges=True
            elif BSTYLE in ('band','minimal'):   # minimal under the floor gets the band's scrim: contrast floor                  # Silo "Edge band": bare text in one strip per edge over a scrim that fades into the poster
                sh="text-shadow:0 1px 3px rgba(0,0,0,.75);font-size:%spx;font-weight:800;letter-spacing:.5px;color:#fff;line-height:%spx"%(fs,ch)
                sc=lambda d: f"linear-gradient({d},rgba(0,0,0,.85) 0,rgba(0,0,0,.6) 55%,rgba(0,0,0,0) 100%)"
                bh=ins+ch+3*ins
                o.append(f"<div class=a style='left:{x}px;top:{y}px;width:{w}px;height:{bh}px;border-radius:{POSTER_RAD}px {3*u}px 0 0;background:{sc('180deg')}'><div style='position:absolute;left:{ins}px;top:{ins}px;display:flex;gap:{3*u}px;{sh}'>{''.join(f'<span>{t}</span>' for t in top)}</div></div>")
                if bot: o.append(f"<div class=a style='left:{x}px;top:{y+h-bh}px;width:{w}px;height:{bh}px;border-radius:0 0 {3*u}px {3*u}px;background:{sc('0deg')}'><div style='position:absolute;left:{ins}px;bottom:{ins}px;{sh}'>{bot}</div></div>")
                continue_badges=True
            else: continue_badges=False
            chip=lambda t: f"<div style='height:{ch}px;line-height:{ch}px;padding:0 {1.5*u}px;border-radius:{1.5*u}px;background:rgba(20,22,26,.78);font-size:{fs}px;font-weight:700;letter-spacing:.3px'>{t}</div>"
            if not continue_badges:
                o.append(f"<div class=a style='left:{x+ins}px;top:{y+ins}px;display:flex;flex-direction:column;gap:{u}px;align-items:flex-start'>{''.join(chip(t) for t in top)}</div>")
                if bot: o.append(f"<div class=a style='left:{x+ins}px;top:{y+h-ins-ch}px'>{chip(bot)}</div>")
        if prog and prog[i%len(prog)]: o.append(f"<div class=a style='left:{x+G_M}px;top:{y+h-G_M}px;width:{w-2*G_M}px;height:{1.5*u}px;border-radius:{u}px;background:rgba(255,255,255,.3)'><div style='width:{prog[i%len(prog)]*100:.0f}%;height:100%;background:#fff;border-radius:{u}px'></div></div>")
        if i in checks: o.append(f"<div class=a style='left:{x+w-G_M-10*u}px;top:{y+G_M}px;width:{10*u}px;height:{10*u}px;border-radius:50%;background:rgba(0,0,0,.6);display:flex;align-items:center;justify-content:center'>{ico('check',6*u)}</div>")
        t=caption(i)
        o.append(f"<div class='a t' style='left:{x}px;top:{y+h+G_S}px;width:{w}px;white-space:nowrap;overflow:hidden;text-overflow:ellipsis;{'' if focus==j else 'color:#c8ccd2'}'>{t}</div>")
    masked(row, o, row_mask())
    return y+h+G_S+TXT['body'][1]
def guides(o):
    o.append(f"<div class=a style='left:{SL}px;top:{T}px;width:{SR-SL}px;height:{B-T}px;outline:{max(1,u/2)}px dashed rgba(255,70,70,.9)'></div>")
    o.append(f"<div class=a style='left:{L}px;top:0;width:{R-L}px;height:{H}px;border-left:{max(1,u/2)}px dotted rgba(80,200,255,.9);border-right:{max(1,u/2)}px dotted rgba(80,200,255,.9)'></div>")
    o.append(f"<div class=a style='left:0;top:{LINE}px;width:{W}px;border-top:{max(1,u/2)}px dotted rgba(80,200,255,.9)'></div>")
    o.append(f"<div class=a style='left:0;top:{IB['logo'][0]}px;width:{W}px;border-top:{max(1,u/2)}px dotted rgba(255,210,80,.8)'></div>")
LOREM = "Lorem ipsum dolor sit amet, consectetur adipiscing elit. Integer vel nunc sed arcu laoreet tincidunt."
MOVIE = sample("movie", {
    "title": "Title 1", "meta": ["2024", "1 h 40 min", "PG", "Adventure", "★ 7.0"],
    "synopsis": LOREM, "credits": "Director 1", "details": ["Stereo", "Subtitles off", "HD"],
    "tagline": "Lorem ipsum dolor sit amet.", "remaining": "54 min left",
})
SERIES = sample("series", {
    "title": "Title 2", "meta": ["2022", "3 Seasons", "TV-MA", "Drama", "★ 8.2"],
    "synopsis": LOREM, "credits": "Cast 1, Cast 2", "details": ["Stereo", "Subtitles off", "HD"],
})
POST = sample_cards("posters", 10)
CW = sample_cards("continue_watching", 6)
EPISODES = sample_cards("episodes", 5)
CAST = sample("cast", [{"name": f"Cast {i+1}", "role": f"Role {i+1}"} for i in range(9)])
PB = sample("badges", [(["1080P", "EAC3"], ""), (["1080P"], "BLURAY"), (["4K", "AC3"], "BLURAY")])


def home(g):
    o=[]; backdrop(o,MOVIE); topbar(o,'Home')
    if BAND=='buttons':
        info(o,MOVIE,[('p','Resume','play',MOVIE["remaining"],.10),('','More info','more',None,0)])
    elif BAND=='drop':
        global IB
        keep=IB; d=BTN_H+G_M; IB={k:(a+d,b+d) for k,(a,b) in keep.items()}; info(o,MOVIE); IB=keep
    else:
        info(o,MOVIE)
    cards(o,'land','Continue Watching',CW,LINE,focus=0,prog=[.10,.14,.47,.17,.11,.24],remaining=MOVIE["remaining"])
    if g: guides(o)
    return o
def library(g):
    o=[]; backdrop(o,MOVIE); topbar(o,'Movies'); info(o,MOVIE)
    cards(o,'poster',sample("poster_heading", "Featured Titles"),POST,LINE,focus=0)
    if g: guides(o)
    return o
def library_scrolled(g):
    # One pitch past the last slot: focus on the last slot, the card before the first slot fades in the left margin.
    o=[]; backdrop(o,MOVIE); topbar(o,'Movies'); info(o,MOVIE)
    n,_,_=fit(MINW['poster'])
    cards(o,'poster',sample("poster_heading", "Featured Titles"),POST,LINE,focus=n-1,scroll=1)
    if g: guides(o)
    return o
def movie(g):
    o=[]; backdrop(o,MOVIE); info(o,MOVIE,[('p','Resume','play',MOVIE["remaining"],.46),('','Restart','restart',None,0),('','Trailer','trailer',None,0),('','Watchlist','plus',None,0),('','','more',None,0)],focus=0)
    n,w,xs=fit(MINW['cast']); p=fl(sn(w)); y=LINE
    o.append(f"<div class='a h' style='left:{L}px;top:{y}px'>Cast &amp; Crew<span style='margin-left:{G_S}px;font-size:{TXT['body'][0]}px;font-weight:500;color:#8a8e96'>24</span></div>"); y+=TXT['head'][1]+G_M
    row=[]
    for i in range(n+1 if PEEK else n):        # the next cast card sits in its slot past the content edge
        x=xs[0]+i*(w+G_M); c=CAST[i%len(CAST)]
        row.append(f"{artwork(c.get("image"), f"left:{x+fl((w-p)/2)}px;top:{y}px;width:{p}px;height:{p}px;border-radius:50%;object-fit:cover;object-position:center 20%", "a")}")
        row.append(f"<div class='a t' style='left:{x}px;top:{y+p+G_S}px;width:{w}px;text-align:center;white-space:nowrap;overflow:hidden;text-overflow:ellipsis'>{E(c["name"])}</div><div class='a cap' style='left:{x}px;top:{y+p+G_S+TXT['body'][1]}px;width:{w}px;text-align:center'>{E(c["role"])}</div>")
    masked(o, row, row_mask())
    if g: guides(o)
    return o
def series(g):
    o=[]; backdrop(o,SERIES); info(o,SERIES,[('p','Continue S3 · E2','play',None,.35),('','Trailer','trailer',None,0),('','Watchlist','plus',None,0),('','','more',None,0)])
    tabs="".join(f"<div class=t style='height:{TAB_H}px;line-height:{TAB_H}px;padding:0 {G_M}px;border-radius:{TAB_H/2}px;{'background:#fff;color:#111;font-weight:600' if i==2 else 'background:rgba(255,255,255,.1);color:#d6d6d6'}'>Season {i+1}</div>" for i in range(3))
    o.append(f"<div class=row style='left:{L}px;top:{LINE}px'>{tabs}<div class=cap style='margin-left:{G_S}px;font-size:{TXT['body'][0]}px'>8 episodes</div></div>")
    cards(o,'land',None,EPISODES,LINE+TAB_H+G_M,focus=1,prog=[0,.35,0,0],checks=(0,),numbered=True)
    if g: guides(o)
    return o
def main():
    pages={'home':home,'library':library,'library-scrolled':library_scrolled,'movie':movie,'series':series}
    for p,fn in pages.items():
        for g in (False,True):
            open(f"{name}-{p}{'-g' if g else ''}{('-'+MODE) if PEEK else ''}{TAG}.html",'w').write(f"<html><head><meta charset=utf-8><style>{css()}</style></head><body><div id=c>{''.join(fn(g))}</div></body></html>")
    if name=='roku':                          # Roku authors FHD and scales to HD by 2/3: every position must be a multiple of 3
        vals={'L':L,'R':R,'line':LINE,'backdrop_left':BACKDROP_LEFT,'backdrop_width':BACKDROP_WIDTH,'backdrop_bottom':BACKDROP_BOTTOM,**{k+str(i):v for k,t in IB.items() for i,v in enumerate(t)},
              **{f'fade_{a}_{e}{i}':v for a,d in edge_fade().items() for e,pair in d.items() for i,v in enumerate(pair)}}
        for k,m in {**MINW, 'calendar': CALENDAR_MIN}.items():
            n,w,xs=fit(m); vals[k+'_w']=w; vals[k+'_h']=fl(w*1.5) if k=='poster' else fl(sn(w)) if k=='cast' else fl(w*9/16); vals.update({f'{k}_x{i}':x for i,x in enumerate(xs)})
        bad={k:v for k,v in vals.items() if abs(v/3-round(v/3))>1e-9}
        print('roku HD whole-pixel check:', 'all multiples of 3' if not bad else bad)
    print(json.dumps({'platform':name,'u':u,'content':[L,R],'line':LINE,'backdrop':[BACKDROP_LEFT,BACKDROP_WIDTH,BACKDROP_BOTTOM],'rows':rows(),'info':IB,'counts':{k:fit(v)[:2] for k,v in MINW.items()},'edge_fade':edge_fade()}))


if __name__ == "__main__":
    main()
