from importlib import import_module
from pathlib import Path
import json
import sys

sys.path.insert(0, str(Path(__file__).resolve().parent))
C = import_module("ui-layout-gen")

# Dialogs and menus use the shared TV layout tokens.
SCRIM="<div class=a style='inset:0;background:rgba(0,0,0,.62)'></div>"
CARD_W=C.fl((C.R-C.L)/2); PAD=C.G_L; CARD_R=C.fl(8*C.u)
FLOATING_SHADOW=f"0 {C.fl(6*C.u)}px {C.fl(20*C.u)}px rgba(0,0,0,.5)"

def page(body,name):
    open(name+'.html','w').write(f"<html><head><meta charset=utf-8><style>{C.css()}</style></head><body><div id=c>{body}</div></body></html>")
def base():
    return "".join(C.movie(False)).replace(" ring", "")  # Hide focus on the page behind the overlay.


def dialog(title,body_html,buttons,focus=0):
    # centred on the safe area; width = half the content width; buttons split the inner width (one button = half)
    iw=CARD_W-2*PAD; nb=len(buttons); bw=C.fl((iw-(nb-1)*C.G_M)/nb) if nb>1 else C.fl(iw/2)
    bs="".join(f"<div class='t{' ring' if i==focus else ''}' style='width:{bw}px;height:{C.BTN_H}px;line-height:{C.BTN_H}px;border-radius:{C.BTN_H/2}px;text-align:center;font-weight:600;{('background:#fff;color:'+('#d22f3f' if k=='danger' else '#111')) if i==focus else 'background:rgba(255,255,255,.1);color:'+('#ff6b78' if k=='danger' else '#fff')}'>{C.E(l)}</div>" for i,(l,k) in enumerate(buttons))
    return (SCRIM+f"<div class=a style='left:{C.W/2-CARD_W/2}px;top:{(C.T+C.B)/2}px;transform:translateY(-50%);width:{CARD_W}px;padding:{PAD}px;border-radius:{CARD_R}px;background:#1b1d22;box-shadow:{FLOATING_SHADOW};text-align:center'>"
            f"<div class=h style='font-size:{C.fl(10*C.u)}px;line-height:{C.fl(12*C.u)}px'>{C.E(title)}</div>{body_html}"
            f"<div style='display:flex;justify-content:center;gap:{C.G_M}px;margin-top:{C.G_L}px'>{bs}</div></div>")
# ---------- Menus and pickers (ui-spec §B.3) ----------
# A row with details is 24u in two lines, the choice on top (body) and its details below (caption, tertiary; #555 focused);
# a row without is one 20u line. A focused row is a pill (radius half its height). The panel is right-anchored on the content
# edge with its bottom level with the opener, capped so it never rises past the safe top: then it shows whole rows plus, at
# each end that can still scroll, a hint that is half of the row it cuts, fading linearly from opaque to 0. The capping math
# mirrors Bale.Core's OverlayMenuLayout (OverlayLayoutTests checks the numbers printed below).
ROW1, ROW2 = C.BTN_H, C.fl(24*C.u)
MENU_PAD = C.G_S; MENU_HDR = C.TXT['head'][1]+C.G_M
def hint(h): return C.fl(h/2)
def menu_fit(heights, available, header=True, divider=0):
    chrome=(MENU_HDR if header else 0)+2*MENU_PAD; full=sum(heights)+divider; space=max(0, available-chrome)
    if full<=space: return {'height':chrome+full,'rows':full,'whole':len(heights),'capped':False}
    whole=used=0                                   # the opening window, whole rows plus the hint of the row they cut
    while whole+1<len(heights) and used+heights[whole]+hint(heights[whole+1])<=space: used+=heights[whole]; whole+=1
    rows=min(space, used+hint(heights[whole]))
    return {'height':min(available, chrome+rows),'rows':rows,'whole':whole,'capped':True}
def menu_window(heights, frame, previous_first, focused):
    n=len(heights)
    above=lambda f: hint(heights[f-1]) if f>0 else 0
    below=lambda l: hint(heights[l+1]) if l<n-1 else 0
    extent=lambda f,l: above(f)+sum(heights[f:l+1])+below(l)
    def last_from(f):
        l=f
        while l+1<n and extent(f,l+1)<=frame: l+=1
        return l
    def first_to(l):
        f=l
        while f>0 and extent(f-1,l)<=frame: f-=1
        return f
    last_first=first_to(n-1); focused=min(max(focused,0),n-1)
    first=min(max(previous_first,0),last_first)
    if focused<first: first=focused
    elif focused>last_from(first): first=first_to(focused)
    first=min(max(first,0),last_first); last=last_from(first)
    return {'first':first,'offset':sum(heights[:first])-above(first),'height':extent(first,last),'above':above(first),'below':below(last)}
def menu_row(r, f, x, y, w):
    t,val,kind=r; h=ROW2 if val else ROW1; right={'chev':'›','check':'✓','':''}[kind]
    label=f"color:#111;font-weight:600" if f else "color:#fff"
    if val:
        text=(f"<div style='flex:1;min-width:0;margin-right:{C.G_S if right else 0}px'>"
              f"<div class=t style='white-space:nowrap;overflow:hidden;text-overflow:ellipsis;{label}'>{C.E(t)}</div>"
              f"<div class=cap style='white-space:nowrap;overflow:hidden;text-overflow:ellipsis;font-weight:400;color:{'#555' if f else '#c8ccd2'}'>{C.E(val)}</div></div>")
    else:
        text=f"<span class=t style='flex:1;min-width:0;white-space:nowrap;overflow:hidden;text-overflow:ellipsis;margin-right:{C.G_S if right else 0}px;{label}'>{C.E(t)}</span>"
    mark=f"<span class=t style='width:{6*C.u}px;text-align:center;{f'color:{C.ACC["mark"]};font-weight:700' if kind=='check' else 'color:#111' if f else ''}'>{right}</span>"
    return (f"<div class=a style='left:{x}px;top:{y}px;width:{w}px;height:{h}px;border-radius:{C.fl(h/2)}px;{'background:#fff;' if f else ''}"
            f"display:flex;align-items:center;padding:0 {C.G_M}px'>{text}{mark}</div>"), h
def panel(header,rows,focus=0,back=False,first=0):
    # `rows`: (label, details, mark) or None for the separator between action groups (dropped when the list is capped)
    items=[r for r in rows if r is not None]; heights=[ROW2 if r[1] else ROW1 for r in items]
    fit=menu_fit(heights, C.IB['buttons'][1]-C.T, divider=C.G_S if None in rows else 0)
    pw=C.MENU_W; x=C.R-pw; y=C.IB['buttons'][1]-fit['height']
    o=[f"<div class=a style='inset:0;background:rgba(0,0,0,.4)'></div><div class=a style='left:{x}px;top:{y}px;width:{pw}px;height:{fit['height']}px;border-radius:{CARD_R}px;background:#1c1e23;box-shadow:{FLOATING_SHADOW};overflow:hidden'>"]
    count=f"<span class=cap style='margin-left:{C.G_S}px;font-size:{C.TXT['body'][0]}px;font-weight:500'>{len(items)}</span>" if fit['capped'] else ""
    o.append(f"<div class='a h' style='left:{MENU_PAD+C.G_M}px;top:{MENU_PAD+C.G_S/2}px'>{('‹&nbsp; ' if back else '')+C.E(header)}{count}</div>")
    vt=MENU_PAD+MENU_HDR; iw=pw-2*MENU_PAD
    if not fit['capped']:
        yy=vt; k=0
        for r in rows:
            if r is None:
                o.append(f"<div class=a style='left:{MENU_PAD+C.G_S}px;top:{yy+C.G_S/2-0.5}px;width:{iw-2*C.G_S}px;height:1px;background:rgba(255,255,255,.1)'></div>"); yy+=C.G_S; continue
            html,h=menu_row(r, k==focus, MENU_PAD, yy, iw); o.append(html); yy+=h; k+=1
        o.append("</div>"); return "".join(o), fit, None
    win=menu_window(heights, fit['rows'], first, focus)
    vy=vt+(fit['rows']-win['height'])/2; vh=win['height']; a,b=win['above'],win['below']
    stops=(f"rgba(0,0,0,0) 0,#000 {a}px," if a else "#000 0,")+(f"#000 {vh-b}px,rgba(0,0,0,0) {vh}px" if b else f"#000 {vh}px")
    o.append(f"<div class=a style='left:0;top:{vy}px;width:{pw}px;height:{vh}px;overflow:hidden;-webkit-mask-image:linear-gradient(180deg,{stops})'>")
    yy=-win['offset']
    for j,r in enumerate(items):
        html,h=menu_row(r, j==focus, MENU_PAD, yy, iw); o.append(html); yy+=h
    o.append("</div></div>")
    return "".join(o), fit, win
def scroll_panel(header,rows,focus,first):
    return panel(header,rows,focus,back=True,first=first)

def main():
    background = base()
    body = (
        f"<div class=t style='margin-top:{C.G_S}px;color:#8a8e96'>{C.DOT.join(map(C.E, C.MOVIE['meta'][:3]))}</div>"
    )
    if tagline := C.MOVIE.get("tagline"):
        body += f"<div class=t style='margin-top:{C.G_M}px;font-style:italic;color:#d6d6d6'>{C.E(tagline)}</div>"
    body += f"<div class=t style='margin-top:{C.G_S}px;color:#fff;text-align:left'>{C.E(C.MOVIE['synopsis'])}</div>"
    page(background + dialog(C.MOVIE["title"], body, [("Close", "")]), "o-reader")

    more = C.sample("more_rows", [
        ("Audio", "Stereo", "chev"), ("Subtitles", "Off", "chev"), ("Quality", "1080p · HD", "chev"),
        None, ("Mark as watched", "", ""), ("Add to collection", "", ""),
    ])
    audio = C.sample("audio_rows", [
        ("Track 1", "EAC3 5.1", "check"), ("Track 2", "EAC3 5.1", ""),
        ("Track 3", "AAC 2.0", ""), ("Track 4", "AC3 5.1", ""), None, ("Original language", "", ""),
    ])
    subtitles = C.sample("subtitles_rows", [
        ("Off", "", "check"), ("Track 1", "SRT", ""), ("Track 2", "SRT · SDH", ""),
        ("Track 3", "SRT", ""), ("Track 4", "SRT", ""), None, ("Subtitle style", "", "chev"),
    ])
    numbers={}
    for name_, (html, fit, win) in {"o-more": panel("More", more), "o-audio": panel("Audio", audio, focus=1, back=True),
                                    "o-subs": panel("Subtitles", subtitles, back=True)}.items():
        page(background + html, name_); numbers[name_]={'top':C.IB['buttons'][1]-fit['height'],**fit}

    body = f"<div class=t style='margin-top:{C.G_S}px;color:#c8ccd2'>You'll need your server address and password to sign in again on this Xbox.</div>"
    page(background + dialog(C.sample("signout_title", "Sign out?"), body, [("Cancel", ""), ("Sign Out", "danger")]), "o-signout")

    tracks = C.sample("long_subtitles", [("Off", "", "check")] + [(f"Track {i}", "SRT", "") for i in range(1, 14)])
    for name_, focus, first in (("o-subs-long-top", 0, 0), ("o-subs-long-mid", 7, 5)):
        html, fit, win = scroll_panel("Subtitles", tracks, focus, first)
        page(background + html, name_); numbers[name_]={'top':C.IB['buttons'][1]-fit['height'],**fit,'window':win}
    print(json.dumps({'platform':C.name,'rows':[ROW1,ROW2],'menus':numbers}))


if __name__ == "__main__":
    main()
