from importlib import import_module
from pathlib import Path
import sys

sys.path.insert(0, str(Path(__file__).resolve().parent))
C = import_module("ui-layout-gen")

# Calendar, Search, grids, Person and Settings use the shared TV layout tokens.
GRID = C.sample_cards("grid", 20)
PERSON = C.sample("person", {
    "name": "Person 1",
    "birth": "Born 1970",
    "bio": C.LOREM,
    "library": [(None, "Title 1", "center"), (None, "Title 2", "center")],
    "filmography": [(f"Title {i+1}", "2024", None, "center") for i in range(9)],
})
RELEASES = [(None, f"Title {i+1}", f"Release {i+1}") for i in range(5)]
CALENDAR = C.sample("calendar", {
    "agenda": {"Fri": RELEASES, "Sun": RELEASES[:2], "Mon": RELEASES[:1]},
    "featured": RELEASES[:4],
    "tiles": {"1": RELEASES[:1], "4": RELEASES[:4], "6": RELEASES[:1]},
    "poster_captions": ["Fri · Release"] * 8,
})

TITLE = C.text("page_title")
HDR_TOP = C.P["search"]["header_top"]
def page(body,name):
    open(name+'.html','w').write(f"<html><head><meta charset=utf-8><style>{C.css()}</style></head><body><div id=c style='background:{C.PAGE_BG}'>{body}</div></body></html>")
def title(o,t,sub=None,y=HDR_TOP):
    o.append(f"<div class=a style='left:{C.L}px;top:{y}px;height:{TITLE[1]}px;line-height:{TITLE[1]}px;font-size:{TITLE[0]}px;font-weight:700'>{C.E(t)}{f'<span class=t style=margin-left:{C.G_M}px;color:{C.QUATERNARY};font-weight:500>{C.E(sub)}</span>' if sub else ''}</div>")
def pills(o,items,sel,y,x=None,right=False,chosen=-1):
    # sel = focused and selected; chosen = selected or active without focus (B.4 Pills)
    y=y+(TITLE[1]-C.TAB_H)/2 if y==HDR_TOP else y
    look=lambda i: C.pill_style(i in (sel, chosen), i==sel)
    p="".join(f"<div class=t style='height:{C.TAB_H}px;line-height:{C.TAB_H}px;padding:0 {C.G_M}px;border-radius:{C.TAB_H/2}px;{look(i)}'>{C.E(t)}</div>" for i,t in enumerate(items))
    pos=f"right:{C.W-C.R}px" if right else f"left:{x if x is not None else C.L}px"
    o.append(f"<div class=row style='{pos};top:{y}px'>{p}</div>")
# Grid pages (ui-spec B.2, owner 12-04 option G1): the header's title line ends on the landing's logo-slot bottom;
# row 1's art starts one L gap below it, row 2's art top sits on the landing row's art top, and the row gap derives
# from those two lines. Rows rest on the same two lines; the next row starts in the bottom margin under the fade.
GRID_SHIFT = C.IB["logo"][1] - C.P["grid"]["title"]["bottom"]
GRID_HDR = C.P["grid"]["title"]["top"] + GRID_SHIFT
GRID_ROW1 = C.P["grid"]["first_art_top"] + GRID_SHIFT
GRID_ROW2 = C.P["grid"]["second_art_top"] + C.LINE - C.D["first_row_line"]
def grid(o,items,rows=None,badges=True,focus=0,fade=True):
    n,w,xs=C.fit('poster'); h=C.height("poster")
    pitch=C.P["grid"]["pitch"] if not GRID_SHIFT and C.POSTER_OVERRIDE is None else GRID_ROW2-GRID_ROW1                      # art + S + caption line + derived gap
    g=o; o=[]
    for r in range(3):
        for c in range(n):
            i=r*n+c; x=xs[c]; y=GRID_ROW1+r*pitch
            o.append(f"{C.artwork(items[i%len(items)].get("image"), f"left:{x}px;top:{y}px;width:{w}px;height:{h}px;border-radius:{C.POSTER_RAD}px;object-fit:cover", f"a{' ring' if i==focus else ''}")}")
            if badges:
                top_b,bot=C.PB[i%len(C.PB)]
                C.badges(o, x, y, w, h, [C.E(t) for t in top_b], C.E(bot))
            o.append(f"<div class='a t' style='left:{x}px;top:{y+h+C.G_S}px;width:{w}px;white-space:nowrap;overflow:hidden;text-overflow:ellipsis;{'' if i==focus else f"color:{C.TERTIARY}"}'>{C.E(items[i%len(items)]["title"])}</div>")
    C.masked(g, o, C.grid_mask(C.IB["logo"][1], GRID_ROW1) if fade else "")
    return GRID_ROW1,n,w
def empty_state(o,heading,hint):
    # Centred on the screen, not on the area under the header (owner 12-04).
    top = C.P["empty"]["top"]
    o.append(f"<div class=a style='left:0;width:{C.W}px;top:{float(top)}px;text-align:center'><div class=h>{C.E(heading)}</div><div class=cap style='margin-top:{C.G_S}px'>{C.E(hint)}</div></div>")
# ---------- Library browse (grid + A–Z rail) ----------
def library_grid(g=False):
    o=[]; C.topbar(o,'Movies'); title(o,'Movies','1,284 titles',y=GRID_HDR)
    pills(o,['Sort: Recently added','Genre: All','Jump to letter'],-1,GRID_HDR+(TITLE[1]-C.TAB_H)/2,right=True)
    grid(o,GRID)
    if g: C.guides(o)
    page("".join(o),'x-library-grid'+('-g' if g else ''))
# A–Z column (ui-spec B.2, owner 12-04 option A+D): fades in at the right edge over the grid. Sizes by distance from
# the highlight; entries stack without gaps, centred in the grid band; the chosen letter (current filter) is accent text, bold.
AZ_W = C.TOK["az_width"]
AZ = C.P["az_column"]
AZ_ROWS = [
    (C.TOK["az_highlight_text"], C.INK, AZ["highlight_weight"]),
    (C.TOK["az_adjacent_text"], C.WHITE, 500),
    (C.TOK["az_near_text"], C.SECONDARY, 500),
    (C.TOK["az_rest_text"], C.QUATERNARY, 500),
]


AZ_GLYPH = 'M3,3 H11 V11 H3 Z M13,3 H21 V11 H13 Z M3,13 H11 V21 H3 Z M13,13 H21 V21 H13 Z'  # the Browse row's mark
def az_column(o,highlight,chosen):
    entries=['All','#']+[chr(c) for c in range(65,91)]
    left = float(AZ["left"])
    scrim_start = float(AZ["scrim_start"])
    if C.POSTER_OVERRIDE is not None:
        n, _, xs = C.fit("poster")
        scrim_start = xs[max(0, n-2)]
    opacity = C.fill("scrim.az")
    o.append(f"<div class=a style='left:0;top:0;width:{C.W}px;height:{C.H}px;"
             f"background:linear-gradient(90deg,{C.FADE_CLEAR} {scrim_start}px,{opacity} {left}px,{opacity} {C.W}px)'></div>")
    k = entries.index(highlight)
    styles = [AZ_ROWS[min(abs(i-k),len(AZ_ROWS)-1)] for i in range(len(entries))]
    rows = [(style["size"], style["line"], color, weight) for style, color, weight in styles]
    y = AZ["tops"][k] if not GRID_SHIFT else C.fl(GRID_ROW1 + (C.B - GRID_ROW1 - sum(row[1] for row in rows))/2)
    for i,(e,(fs,lh,col,wt)) in enumerate(zip(entries,rows)):
        if i==k:
            o.append(f"<div class=a style='left:{left}px;top:{y}px;width:{AZ_W}px;height:{lh}px;border-radius:{C.TOK["az_chip_radius"]}px;background:{C.FOCUSED_FILL}'></div>")
        elif e==chosen: col=C.ACC['text']; wt=AZ["chosen_weight"]      # accent text (§2.2 Accent) plus weight: never colour alone
        if e=='All':                                   # the grid glyph (B.2.3), not the word
            box=round(fs*C.TOK["az_glyph_box"],2)
            o.append(f"<div class=a style='left:{left}px;top:{y}px;width:{AZ_W}px;height:{lh}px;display:flex;align-items:center;justify-content:center'>"
                     f"<svg viewBox='0 0 24 24' width='{box}' height='{box}' style='display:block'><path fill='{col}' d='{AZ_GLYPH}'/></svg></div>")
        else:
            o.append(f"<div class=a style='left:{left}px;top:{y}px;width:{AZ_W}px;height:{lh}px;line-height:{lh}px;font-size:{fs}px;font-weight:{wt};color:{col};text-align:center'>{C.E(e)}</div>")
        y+=lh
def library_az(g=False):
    o=[]
    grid(o,GRID,focus=-1)
    az_column(o,'M','C')
    C.topbar(o,'Movies')                           # the bar and the header stay above the scrim
    title(o,'Movies','1,284 titles',y=GRID_HDR)
    pills(o,['Sort: Recently added','Genre: All','Jump to letter'],-1,GRID_HDR+(TITLE[1]-C.TAB_H)/2,right=True,chosen=2)
    if g: C.guides(o)
    page("".join(o),'x-library-az'+('-g' if g else ''))
def favorites_empty():
    o=[]; C.topbar(o,'For You'); title(o,'Favorites',y=GRID_HDR)
    pills(o,['Movies','Series'],0,GRID_HDR+(TITLE[1]-C.TAB_H)/2,right=True)
    empty_state(o,'No favorite movies','Favorite a movie and it shows up here.')
    page("".join(o),'x-favorites-empty')
# ---------- Collection ----------
def collection():
    o=[]; C.topbar(o,'Movies'); title(o,C.sample('collection_title', 'Collection 1'),'20 movies',y=GRID_HDR)
    pills(o,['Sort: Release date','Filter'],-1,GRID_HDR+(TITLE[1]-C.TAB_H)/2,right=True)
    grid(o,GRID[2:]+GRID[:2])
    page("".join(o),'x-collection')
# ---------- Search ----------
def search():
    o=[]
    y=HDR_TOP
    o.append(f"<div class=a style='left:{C.L}px;top:{C.T}px;height:{C.BAR_H}px;line-height:{C.BAR_H}px;font-size:{C.TXT['body'][0]}px;font-weight:700;letter-spacing:{2*C.u}px'>BALE</div>")
    fw=C.P["search"]["field_width"]
    o.append(f"<div class='a ring' style='left:{C.L}px;top:{y}px;width:{fw}px;height:{C.BTN_H}px;border-radius:{C.BTN_H/2}px;background:{C.PILL_FILL};display:flex;align-items:center;gap:{C.G_S}px;padding:0 {8*C.u}px;font-size:{C.TXT['body'][0]}px'><svg width='{8*C.u}' height='{8*C.u}' viewBox='0 0 24 24'><circle cx='11' cy='11' r='6.5' fill='none' stroke='#fff' stroke-width='2.2'/><path d='M16 16l4.5 4.5' stroke='#fff' stroke-width='2.2' stroke-linecap='round'/></svg>{C.E(C.sample("search_query", "Title"))}<span style='width:{C.u}px;height:{8*C.u}px;background:#fff;opacity:.8'></span></div>")
    pills(o,['All','Movies','Series','People'],-1,y+(C.BTN_H-C.TAB_H)/2,right=True,chosen=0)
    grid(o,GRID,focus=-1)
    page("".join(o),'x-search')
# ---------- Person ----------
def person():
    o=[]; C.backdrop(o,C.MOVIE)
    ib=C.IB; lo=ib['logo']; ph=lo[1]-lo[0]
    o.append(f"{C.artwork(PERSON.get("photo"), f"left:{C.L}px;top:{lo[0]}px;width:{ph}px;height:{ph}px;border-radius:50%;object-fit:cover;object-position:center 20%", "a")}")
    o.append(f"<div class=a style='left:{C.L+ph+C.G_M}px;top:{lo[1]-TITLE[1]}px;height:{TITLE[1]}px;line-height:{TITLE[1]}px;font-size:{TITLE[0]}px;font-weight:700'>{C.E(PERSON['name'])}</div>")
    o.append(f"<div class='a t' style='left:{C.L}px;top:{ib['meta'][0]}px;color:{C.SECONDARY}'>Actor &nbsp;·&nbsp; {C.E(PERSON['birth'])}</div>")
    o.append(f"<div class='a t' style='left:{C.L}px;top:{ib['syn'][0]}px;width:{C.P["info"]["synopsis_width"]}px;display:-webkit-box;-webkit-line-clamp:{C.SYN};-webkit-box-orient:vertical;overflow:hidden;color:{C.WHITE}'>{C.E(PERSON['bio'])}</div>")
    o.append(f"<div class='a t' style='left:{C.L}px;top:{ib['details'][0]}px;color:{C.QUATERNARY}'>2 titles in your library &nbsp;·&nbsp; 96 credits</div>")
    o.append(f"<div class='a h' style='left:{C.L}px;top:{C.LINE}px'>In Your Library</div>")
    n,w,xs=C.fit('poster'); h=C.height("poster"); y=C.LINE+C.D["heading_to_art"]
    for i,(src,t,pos) in enumerate(PERSON["library"]):
        o.append(f"{C.artwork(src, f"left:{xs[i]}px;top:{y}px;width:{w}px;height:{h}px;border-radius:{C.POSTER_RAD}px;object-fit:cover;object-position:{C.E(pos)}", f"a{' ring' if i==0 else ''}")}")
        o.append(f"<div class='a t' style='left:{xs[i]}px;top:{y+h+C.G_S}px;width:{w}px;{'' if i==0 else f"color:{C.TERTIARY}"}'>{C.E(t)}</div>")
    page("".join(o),'x-person')
# ---------- Calendar ----------
def calendar():
    o=[]; C.topbar(o,'Calendar'); title(o,'This Week','Dec 1 – 7')
    pills(o,['All','Movies','Series'],-1,HDR_TOP,right=True,chosen=0)
    days=[('Mon','1'),('Tue','2'),('Wed','3'),('Thu','4'),('Fri','5'),('Sat','6'),('Sun','7')]
    dw=(C.R-C.L-6*C.G_S)/7; y=HDR_TOP+TITLE[1]+C.G_M
    for i,(d,n_) in enumerate(days):
        sel=i==4
        o.append(f"<div class=a style='left:{C.L+i*(dw+C.G_S)}px;top:{y}px;width:{dw}px;height:{C.BTN_H+C.G_M}px;border-radius:{6*C.u}px;{'background:#fff;color:#111' if sel else 'background:rgba(255,255,255,.07)'};text-align:center'><div class=cap style='margin-top:{C.G_S}px;{'color:#555' if sel else ''}'>{d}</div><div style='font-size:{8*C.u}px;line-height:{10*C.u}px;font-weight:700'>{n_}</div>{'' if i not in (1,4,6) else f'<div style=position:absolute;left:50%;bottom:{C.G_S}px;width:{2*C.u}px;height:{2*C.u}px;margin-left:-{C.u}px;border-radius:50%;background:{C.ACC['mark']}></div>'}</div>")
    # day row: bottom-anchored landscape cards (same row height as everywhere)
    n,w,xs=C.fit('land'); h=C.height("land"); rowh=C.TXT['head'][1]+C.G_M+h+C.G_S+C.TXT['body'][1]+C.TXT['cap'][1]
    ry=C.B-rowh
    o.append(f"<div class='a h' style='left:{C.L}px;top:{ry}px'>Friday, December 5</div>")
    items = CALENDAR["featured"]
    for i,(src,t,sub) in enumerate(items):
        y2=ry+C.TXT['head'][1]+C.G_M
        o.append(f"{C.artwork(src, f"left:{xs[i]}px;top:{y2}px;width:{w}px;height:{h}px;border-radius:{C.RAD}px;object-fit:cover", f"a{' ring' if i==0 else ''}")}")
        o.append(f"<div class='a t' style='left:{xs[i]}px;top:{y2+h+C.G_S}px;width:{w}px;white-space:nowrap;overflow:hidden;text-overflow:ellipsis'>{C.E(t)}</div><div class='a cap' style='left:{xs[i]}px;top:{y2+h+C.G_S+C.TXT['body'][1]}px'>{C.E(sub)}</div>")
    page("".join(o),'x-calendar')
# ---------- Settings ----------
def settings():
    o=[]; C.topbar(o,''); title(o,'Settings')
    cats=['Account','Playback','Audio','Subtitles','Display','Network','About']
    cw=(C.R-C.L)/4; y0=HDR_TOP+TITLE[1]+C.G_L
    for i,c in enumerate(cats):
        sel=i==1
        o.append(f"<div class='a t' style='left:{C.L}px;top:{y0+i*(C.BTN_H+C.G_S)}px;width:{cw}px;height:{C.BTN_H}px;line-height:{C.BTN_H}px;padding:0 {8*C.u}px;border-radius:{C.BTN_H/2}px;{'background:rgba(255,255,255,.14);font-weight:600' if sel else f"color:{C.TERTIARY}"}'>{c}</div>")
    rows=[('Video quality','Auto'),('Match display resolution','On'),('Autoplay next episode','On'),('Skip intros','Ask'),('Resume from','Where I left off'),('Speed test','Run test')]
    x=C.L+cw+C.G_L; rw=C.R-x
    for i,(k,v) in enumerate(rows):
        f=i==0
        o.append(f"<div class='a t{' ring' if f else ''}' style='left:{x}px;top:{y0+i*(C.BTN_H+C.G_S)}px;width:{rw}px;height:{C.BTN_H}px;padding:0 {8*C.u}px;border-radius:{6*C.u}px;display:flex;align-items:center;background:{'#fff;color:#111' if f else 'rgba(255,255,255,.06)'}'><span style='flex:1;font-weight:{600 if f else 500}'>{k}</span><span style='color:{'#555' if f else '#8a8e96'};margin-right:{C.G_S}px'>{v}</span>{'›'}</div>")
    o.append(f"<div class='a cap' style='left:{x}px;top:{y0+len(rows)*(C.BTN_H+C.G_S)+C.G_S}px;width:{rw}px;font-size:{C.TXT['body'][0]}px'>Auto picks the best version your connection and TV can play.</div>")
    page("".join(o),'x-settings')
# ---------- Polish: Calendar v2 (week overview tiles fill the space above a bottom-anchored day row; next day fades below) ----------
def calendar2():
    o=[]; C.topbar(o,'Calendar'); title(o,'This Week','Dec 1 – 7')
    pills(o,['All','Movies','Series'],-1,HDR_TOP,right=True,chosen=0)
    n,w,xs=C.fit('land'); h=C.height("land"); rowh=C.TXT['head'][1]+C.G_M+h+C.G_S+C.TXT['body'][1]+C.TXT['cap'][1]
    ry=C.B-C.G_M-rowh                         # day row ends one M gap above the safe bottom; the next day starts on it
    ty=HDR_TOP+TITLE[1]+C.G_M; th=ry-C.G_L-ty  # week tiles take exactly the space between header and day row
    dw=(C.R-C.L-6*C.G_S)/7
    rel = CALENDAR["tiles"]
    for i,(d,n_) in enumerate([('Mon','1'),('Tue','2'),('Wed','3'),('Thu','4'),('Fri','5'),('Sat','6'),('Sun','7')]):
        sel=i==4; x=C.L+i*(dw+C.G_S); r=rel.get(str(i), [])
        tw=dw-2*C.G_S; tth=C.fl(tw*9/16)
        inner=f"<div class=cap style='position:absolute;left:{C.G_S}px;top:{C.G_S}px;{'color:#555' if sel else ''}'>{d}</div><div style='position:absolute;right:{C.G_S}px;top:{C.G_S}px;font-size:{8*C.u}px;line-height:{8*C.u}px;font-weight:700'>{n_}</div>"
        if r:
            inner+=f"{C.artwork(r[0][0], f"position:absolute;left:{C.G_S}px;bottom:{C.G_S+C.TXT['cap'][1]}px;width:{tw}px;height:{tth}px;border-radius:{C.POSTER_RAD}px;object-fit:cover")}"
            inner+=f"<div class=cap style='position:absolute;left:{C.G_S}px;bottom:{C.G_S}px;width:{tw}px;white-space:nowrap;overflow:hidden;text-overflow:ellipsis;{'color:#333' if sel else ''}'>{C.E(r[0][1])}{f' +{len(r)-1}' if len(r)>1 else ''}</div>"
        else:
            inner+=f"<div class=cap style='position:absolute;left:{C.G_S}px;bottom:{C.G_S}px;{'color:#555' if sel else ''}'>Nothing new</div>"
        o.append(f"<div class=a style='left:{x}px;top:{ty}px;width:{dw}px;height:{th}px;border-radius:{6*C.u}px;{'background:#fff;color:#111' if sel else 'background:rgba(255,255,255,.07)'}'>{inner}</div>")
    def dayrow(y,label,items,faded=False):
        oo=[f"<div class='a h' style='left:{C.L}px;top:{y}px'>{label}</div>"]; y2=y+C.TXT['head'][1]+C.G_M
        for i,(src,t,sub) in enumerate(items[:n]):
            oo.append(f"{C.artwork(src, f"left:{xs[i]}px;top:{y2}px;width:{w}px;height:{h}px;border-radius:{C.RAD}px;object-fit:cover", f"a{' ring' if (i==0 and not faded) else ''}")}")
            oo.append(f"<div class='a t' style='left:{xs[i]}px;top:{y2+h+C.G_S}px;width:{w}px;white-space:nowrap;overflow:hidden;text-overflow:ellipsis'>{C.E(t)}</div><div class='a cap' style='left:{xs[i]}px;top:{y2+h+C.G_S+C.TXT['body'][1]}px'>{C.E(sub)}</div>")
        if faded:
            mask=[]; C.masked(mask, oo, C.grid_mask()); return ''.join(mask)
        return ''.join(oo)
    o.append(dayrow(ry, 'Friday, December 5', CALENDAR["featured"]))
    o.append(dayrow(C.B, 'Sunday, December 7', CALENDAR["agenda"]["Sun"][:1], faded=True))
    page("".join(o),'x-calendar2')
# ---------- Polish: Person v2 (filmography fills the row; titles not in the library are text cards) ----------
def person2():
    o=[]; C.backdrop(o,C.MOVIE)
    ib=C.IB; lo=ib['logo']; ph=lo[1]-lo[0]
    o.append(f"{C.artwork(PERSON.get("photo"), f"left:{C.L}px;top:{lo[0]}px;width:{ph}px;height:{ph}px;border-radius:50%;object-fit:cover;object-position:center 20%", "a")}")
    o.append(f"<div class=a style='left:{C.L+ph+C.G_M}px;top:{lo[1]-TITLE[1]}px;height:{TITLE[1]}px;line-height:{TITLE[1]}px;font-size:{TITLE[0]}px;font-weight:700'>{C.E(PERSON['name'])}</div>")
    o.append(f"<div class='a t' style='left:{C.L}px;top:{ib['meta'][0]}px;color:{C.SECONDARY}'>Actor &nbsp;·&nbsp; {C.E(PERSON['birth'])}</div>")
    o.append(f"<div class='a t' style='left:{C.L}px;top:{ib['syn'][0]}px;width:{C.P["info"]["synopsis_width"]}px;display:-webkit-box;-webkit-line-clamp:{C.SYN};-webkit-box-orient:vertical;overflow:hidden;color:{C.WHITE}'>{C.E(PERSON['bio'])}</div>")
    o.append(f"<div class='a t' style='left:{C.L}px;top:{ib['details'][0]}px;color:{C.QUATERNARY}'>2 in your library &nbsp;·&nbsp; 96 credits</div>")
    o.append(f"<div class='a h' style='left:{C.L}px;top:{C.LINE}px'>Filmography<span style='margin-left:{C.G_S}px;font-size:{C.TXT['body'][0]}px;font-weight:500;color:{C.QUATERNARY}'>In your library first</span></div>")
    nn,w,xs=C.fit('poster'); h=C.height("poster"); y=C.LINE+C.D["heading_to_art"]
    films = PERSON["filmography"]
    for i,(t,yr,src,pos) in enumerate(films[:nn]):
        x=xs[i]
        if src: o.append(f"{C.artwork(src, f"left:{x}px;top:{y}px;width:{w}px;height:{h}px;border-radius:{C.POSTER_RAD}px;object-fit:cover;object-position:{C.E(pos)}", f"a{' ring' if i==0 else ''}")}")
        else: o.append(f"<div class=a style='left:{x}px;top:{y}px;width:{w}px;height:{h}px;border-radius:{C.POSTER_RAD}px;background:rgba(255,255,255,.06);border:{C.u/2}px dashed rgba(255,255,255,.14);display:flex;flex-direction:column;justify-content:flex-end;padding:{C.G_S}px'><div class=t style='font-weight:600;color:#c8ccd2;line-height:{C.TXT['body'][1]}px'>{C.E(t)}</div></div>")
        o.append(f"<div class='a t' style='left:{x}px;top:{y+h+C.G_S}px;width:{w}px;white-space:nowrap;overflow:hidden;text-overflow:ellipsis;{'' if i==0 else f"color:{C.TERTIARY}" if src else f"color:{C.QUATERNARY}"}'>{C.E(t) if src else C.E(yr)}</div>")
    page("".join(o),'x-person2')
# ---------- Calendar alternatives ----------
REL = CALENDAR["agenda"]
def daypills(o,sel):
    days=[('Mon',1),('Tue',2),('Wed',3),('Thu',4),('Fri',5),('Sat',6),('Sun',7)]; has={'Tue','Fri','Sun'}
    p=""
    for d,n_ in days:
        s_=d==sel
        dot=f"<span style='display:inline-block;width:{2*C.u}px;height:{2*C.u}px;border-radius:50%;margin-left:{C.G_S}px;vertical-align:middle;background:{C.ACC['mark']};opacity:{1 if d in has else 0}'></span>"
        p+=f"<div class=t style='height:{C.TAB_H}px;line-height:{C.TAB_H}px;padding:0 {C.G_M}px;border-radius:{C.TAB_H/2}px;{C.pill_style(s_)}'>{d} {n_}{dot}</div>"
    p+=f"<div class=t style='height:{C.TAB_H}px;line-height:{C.TAB_H}px;padding:0 {C.G_M}px;border-radius:{C.TAB_H/2}px;margin-left:{C.G_M}px;{C.pill_style()}'>All types ▾</div>"
    o.append(f"<div class=row style='right:{C.W-C.R}px;top:{HDR_TOP+(TITLE[1]-C.TAB_H)/2}px'>{p}</div>")
def dayrows(o,kind,days):
    # rows bottom-anchored like grids: last full row ends one M gap above the safe bottom, the next day fades below it
    n,w,xs=C.fit('calendar' if kind=='land' else 'poster')
    h=C.height("calendar" if kind=="land" else "poster")
    rowh = C.D["rows"]["calendar"] if kind == "land" else C.D["rows"]["poster"] + h - C.D["art"]["poster_height"]
    full=len(days)-1
    top = (C.P["calendar"]["first_row_top"] if kind == "land" and full == C.P["calendar"]["resting_rows"]
           else C.B-C.G_M-full*rowh-(full-1)*C.G_M)
    for k,(label,items) in enumerate(days):
        y=top+k*(rowh+C.G_M); fade=k==full; oo=[f"<div class='a h' style='left:{C.L}px;top:{y}px'>{label}</div>"]; y2=y+C.TXT['head'][1]+C.G_M
        for i,(src,t,sub) in enumerate(items[:n]):
            if kind=='land':
                oo.append(f"{C.artwork(src, f"left:{xs[i]}px;top:{y2}px;width:{w}px;height:{h}px;border-radius:{C.RAD}px;object-fit:cover", f"a{' ring' if (k==0 and i==0) else ''}")}")
                oo.append(f"<div class='a t' style='left:{xs[i]}px;top:{y2+h+C.G_S}px;width:{w}px;white-space:nowrap;overflow:hidden;text-overflow:ellipsis'>{C.E(t)}</div><div class='a cap' style='left:{xs[i]}px;top:{y2+h+C.G_S+C.TXT['body'][1]}px'>{C.E(sub)}</div>")
            else:
                oo.append(f"{C.artwork(src, f"left:{xs[i]}px;top:{y2}px;width:{w}px;height:{h}px;border-radius:{C.POSTER_RAD}px;object-fit:cover", f"a{' ring' if (k==0 and i==0) else ''}")}")
                oo.append(f"<div class='a t' style='left:{xs[i]}px;top:{y2+h+C.G_S}px;width:{w}px;white-space:nowrap;overflow:hidden;text-overflow:ellipsis'>{C.E(sub)}</div>")
        if fade: C.masked(o, oo, C.grid_mask())   # the next day fades across the bottom margin
        else: o.append(''.join(oo))
def calendarA():
    o=[]; C.topbar(o,'Calendar'); title(o,'This Week'); daypills(o,'Fri')
    dayrows(o,'land',[('Friday, December 5 · Today',REL['Fri']),('Sunday, December 7',REL['Sun']),('Monday, December 8',REL['Mon'])])
    page("".join(o),'x-calendarA')
def calendarB():
    o=[]; C.topbar(o,'Calendar'); title(o,'This Week'); daypills(o,'Fri')
    P = [(item.get("image"), item["title"], caption)
         for item, caption in zip(GRID, CALENDAR["poster_captions"])]
    dayrows(o,'poster',[('Friday, December 5 · Today',P),('Sunday, December 7',[(item.get("image"), item["title"], "Sun") for item in GRID[10:18]])])
    page("".join(o),'x-calendarB')
# ---------- Person options (library-only filmography, as Silo returns it) ----------
def person_head(o,backdrop_on=True):
    if backdrop_on: C.backdrop(o,C.MOVIE)
    ib=C.IB; lo=ib['logo']; ph=lo[1]-lo[0]
    o.append(f"{C.artwork(PERSON.get("photo"), f"left:{C.L}px;top:{lo[0]}px;width:{ph}px;height:{ph}px;border-radius:50%;object-fit:cover;object-position:center 20%", "a")}")
    o.append(f"<div class=a style='left:{C.L+ph+C.G_M}px;top:{lo[1]-TITLE[1]}px;height:{TITLE[1]}px;line-height:{TITLE[1]}px;font-size:{TITLE[0]}px;font-weight:700'>{C.E(PERSON['name'])}</div>")
    o.append(f"<div class='a t' style='left:{C.L}px;top:{ib['meta'][0]}px;color:{C.SECONDARY}'>{C.E(PERSON['birth'])}</div>")
    o.append(f"<div class='a t' style='left:{C.L}px;top:{ib['syn'][0]}px;width:{C.P["info"]["synopsis_width"]}px;display:-webkit-box;-webkit-line-clamp:{C.SYN};-webkit-box-orient:vertical;overflow:hidden;color:{C.WHITE}'>{C.E(PERSON['bio'])}</div>")
def works_row(o,items,filters):
    p="".join(f"<div class=t style='height:{C.TAB_H}px;line-height:{C.TAB_H}px;padding:0 {C.G_M}px;border-radius:{C.TAB_H/2}px;{C.pill_style(i==0)}'>{C.E(f)}</div>" for i,f in enumerate(filters))
    o.append(f"<div class=row style='left:{C.L}px;top:{C.LINE-(C.TAB_H-C.TXT['head'][1])/2}px'><div class=h style='margin-right:{C.G_M}px'>In Your Library</div>{p}</div>")
    n,w,xs=C.fit('poster'); h=C.height("poster"); y=C.LINE+C.D["heading_to_art"]
    row=[]
    for i,(src,t,pos) in enumerate(items[:n+1]):   # the next card sits in its slot past the content edge
        x=xs[0]+i*C.pitch("poster")
        row.append(f"{C.artwork(src, f"left:{x}px;top:{y}px;width:{w}px;height:{h}px;border-radius:{C.POSTER_RAD}px;object-fit:cover;object-position:{C.E(pos)}", f"a{' ring' if i==0 else ''}")}")
        row.append(f"<div class='a t' style='left:{x}px;top:{y+h+C.G_S}px;width:{w}px;white-space:nowrap;overflow:hidden;text-overflow:ellipsis;{'' if i==0 else f"color:{C.TERTIARY}"}'>{C.E(t)}</div>")
    C.masked(o, row, C.row_mask())
DJ = PERSON["library"]
def personP1():
    o=[]; person_head(o); o.append(f"<div class='a t' style='left:{C.L}px;top:{C.IB['details'][0]}px;color:{C.QUATERNARY}'>Actor &nbsp;·&nbsp; 2 titles in your library</div>")
    works_row(o,DJ,['All 2','Movies 2']); page("".join(o),'x-personP1')
def personP2():
    o=[]; person_head(o,backdrop_on=False)
    o.append(f"<div class='a t' style='left:{C.L}px;top:{C.IB['details'][0]}px;color:{C.QUATERNARY}'>Actor &nbsp;·&nbsp; 2 titles in your library</div>")
    works_row(o,DJ,['All 2','Movies 2']); page("".join(o),'x-personP2')
def personP3():
    o=[]; person_head(o); o.append(f"<div class='a t' style='left:{C.L}px;top:{C.IB['details'][0]}px;color:{C.QUATERNARY}'>Actor &nbsp;·&nbsp; 14 titles in your library</div>")
    works_row(o,[(item.get("image"), item["title"], "center") for item in GRID[:10]],['All 14','Movies 12','Series 2']); page("".join(o),'x-personP3')


if __name__ == "__main__":
    library_grid()
    library_grid(True)
    library_az()
    library_az(True)
    collection()
    favorites_empty()
    search()
    person()
    calendar()
    settings()
    calendar2()
    person2()
    calendarA()
    calendarB()
    personP1()
    personP2()
    personP3()
