from importlib import import_module
from pathlib import Path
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
def panel(header,rows,focus=0,back=False):
    # panel: right-anchored on the content edge, as tall as its rows (capped at the safe height, then it scrolls);
    # its bottom sits level with the button that opened it, clamped so it never leaves the safe area
    pw=C.MENU_W; rh=C.BTN_H; pad=C.G_S
    hh=(C.TXT['head'][1]+C.G_M) if header else 0
    ph=min(C.B-C.T, hh+sum(C.G_S if r is None else rh for r in rows)+2*pad)
    x=C.R-pw; y=min(max(C.T, C.IB['buttons'][1]-ph), C.B-ph)
    o=[f"<div class=a style='inset:0;background:rgba(0,0,0,.4)'></div><div class=a style='left:{x}px;top:{y}px;width:{pw}px;height:{ph}px;border-radius:{CARD_R}px;background:#1c1e23;box-shadow:{FLOATING_SHADOW}'></div>"]
    yy=y+pad
    if header:
        o.append(f"<div class='a h' style='left:{x+pad+C.G_M}px;top:{yy+C.G_S/2}px'>{('‹&nbsp; ' if back else '')+C.E(header)}</div>"); yy+=hh
    for j,r in enumerate(rows):
        if r is None: o.append(f"<div class=a style='left:{x+C.G_M}px;top:{yy+C.G_S/2-0.5}px;width:{pw-2*C.G_M}px;height:1px;background:rgba(255,255,255,.1)'></div>"); yy+=C.G_S; continue
        t,val,kind=r; f=j==focus
        right={'chev':'›','check':'✓','':''}[kind]
        o.append(f"<div class='a t' style='left:{x+pad}px;top:{yy}px;width:{pw-2*pad}px;height:{rh}px;border-radius:{rh/2}px;{'background:#fff;color:#111;font-weight:600;' if f else ''}display:flex;align-items:center;padding:0 {C.G_M}px'><span style='flex:1'>{C.E(t)}</span><span style='color:{'#555' if f else '#8a8e96'};margin-right:{C.G_S if right else 0}px'>{C.E(val)}</span><span style='width:{6*C.u}px;text-align:center;{'color:#2bb3e8;font-weight:700' if kind=='check' else ''}'>{right}</span></div>")
        yy+=rh
    return "".join(o)
# ---------- Long lists: capped panel that scrolls ----------
def scroll_panel(header,rows,focus,first):
    # cap: the panel never rises above the safe top while its bottom stays level with the opener's button row,
    # and it shows whole rows plus half a row as the "more below/above" hint, faded like row ends
    pw=C.MENU_W; rh=C.BTN_H; pad=C.G_S; hh=C.TXT['head'][1]+C.G_M
    cap=C.IB['buttons'][1]-C.T
    n=int((cap-hh-2*pad-rh/2)//rh)
    ph=hh+2*pad+n*rh+rh/2
    x=C.R-pw; y=C.IB['buttons'][1]-ph
    o=[f"<div class=a style='inset:0;background:rgba(0,0,0,.4)'></div><div class=a style='left:{x}px;top:{y}px;width:{pw}px;height:{ph}px;border-radius:{CARD_R}px;background:#1c1e23;box-shadow:{FLOATING_SHADOW};overflow:hidden'>"]
    o.append(f"<div class='a h' style='left:{pad+C.G_M}px;top:{pad+C.G_S/2}px'>‹&nbsp; {C.E(header)}<span class=cap style='margin-left:{C.G_S}px;font-size:{C.TXT['body'][0]}px;font-weight:500'>{len(rows)}</span></div>")
    vt=pad+hh; vh=ph-vt-pad
    top_fade='rgba(0,0,0,0) 0,#000 %spx,'%(rh/2) if first>0 else ''
    o.append(f"<div class=a style='left:0;top:{vt}px;width:{pw}px;height:{vh}px;overflow:hidden;-webkit-mask-image:linear-gradient(180deg,{top_fade}#000 {vh-rh/2}px,rgba(0,0,0,.15) {vh}px)'>")
    off=-(first*rh) + (rh/2 if first>0 else 0)
    for j,(t,val,kind) in enumerate(rows):
        f=j==focus; right={'check':'✓','':'','chev':'›'}[kind]
        o.append(f"<div class='a t' style='left:{pad}px;top:{off+j*rh}px;width:{pw-2*pad}px;height:{rh}px;border-radius:{rh/2}px;{'background:#fff;color:#111;font-weight:600;' if f else ''}display:flex;align-items:center;padding:0 {C.G_M}px'><span style='flex:1'>{C.E(t)}</span><span style='color:{'#555' if f else '#8a8e96'};margin-right:{C.G_S if right else 0}px'>{C.E(val)}</span><span style='width:{6*C.u}px;text-align:center;{'color:#2bb3e8;font-weight:700' if kind=='check' else ''}'>{right}</span></div>")
    o.append("</div></div>")
    return "".join(o)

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
    page(background + panel("More", more), "o-more")
    page(background + panel("Audio", audio, focus=1, back=True), "o-audio")
    page(background + panel("Subtitles", subtitles, back=True), "o-subs")

    body = f"<div class=t style='margin-top:{C.G_S}px;color:#c8ccd2'>You'll need your server address and password to sign in again on this Xbox.</div>"
    page(background + dialog(C.sample("signout_title", "Sign out?"), body, [("Cancel", ""), ("Sign Out", "danger")]), "o-signout")

    tracks = C.sample("long_subtitles", [("Off", "", "check")] + [(f"Track {i}", "SRT", "") for i in range(1, 14)])
    page(background + scroll_panel("Subtitles", tracks, 0, 0), "o-subs-long-top")
    page(background + scroll_panel("Subtitles", tracks, 7, 5), "o-subs-long-mid")


if __name__ == "__main__":
    main()
