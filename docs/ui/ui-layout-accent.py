# Accent sheet (ui-spec §2.2 "Accent", draft): every accent use on one screen, for one server accent.
# BALE_ACCENT=#rrggbb picks the accent (default #2BB3E8); writes x-accent-<hex>.html to the current directory.
from importlib import import_module
from pathlib import Path
import sys

sys.path.insert(0, str(Path(__file__).resolve().parent))
C = import_module("ui-layout-gen")
A = C.ACC
u, E = C.u, C.E
GRID = C.sample_cards("grid", 20)


def pill(text, state):
    # state: 'selected' (accent tint + accent text), 'focus' (white), '' (rest)
    style = {'selected': f"background:{A['tint']};color:{A['text']};font-weight:600",
             'focus': C.FOCUS_STYLE,
             '': C.PILL_STYLE}[state]
    return (f"<div class=t style='height:{C.TAB_H}px;line-height:{C.TAB_H}px;padding:0 {C.G_M}px;"
            f"border-radius:{C.TAB_H/2}px;{style}'>{E(text)}</div>")


def topbar(o):
    o.append(f"<div class=a style='left:{C.L}px;top:{C.T}px;height:{C.BAR_H}px;line-height:{C.BAR_H}px;font-size:{C.TXT['body'][0]}px;font-weight:700;letter-spacing:{2*u}px'>BALE</div>")
    tabs = "".join(pill(t, 'selected' if t == 'For You' else '') for t in ['Home', 'Movies', 'Series', 'For You', 'Calendar'])
    o.append(f"<div class=row style='left:{C.W/2}px;top:{C.T}px;transform:translateX(-50%)'>{tabs}</div>")
    o.append(f"<div class=a style='left:{C.R-C.BAR_H}px;top:{C.T}px;width:{C.BAR_H}px;height:{C.BAR_H}px;border-radius:50%;background:#c77d3a;font-size:{C.TXT['body'][0]}px;font-weight:700;text-align:center;line-height:{C.BAR_H}px'>B</div>")


def label(o, x, y, text):
    o.append(f"<div class='a cap' style='left:{x}px;top:{y}px'>{E(text)}</div>")


def posters(o, y):
    n, w, xs = C.fit("poster"); h = C.height("poster")
    progress = [0.35, 0, 0.8, 0, 0.1, 0, 0.6, 0]
    for j in range(n):
        x = xs[j]; item = GRID[j % len(GRID)]
        o.append(C.artwork(item.get("image"), f"left:{x}px;top:{y}px;width:{w}px;height:{h}px;border-radius:{C.POSTER_RAD}px;object-fit:cover", "a ring" if j == 2 else "a"))
        if progress[j % len(progress)]:
            o.append(f"<div class=a style='left:{x+C.G_M}px;top:{y+h-C.G_M}px;width:{w-2*C.G_M}px;height:{float(C.TOK["card_progress_height"])}px;border-radius:{u}px;background:rgba(0,0,0,.55);box-shadow:0 0 0 {0.5*u}px rgba(0,0,0,.45)'><div style='width:{progress[j % len(progress)]*100:.0f}%;height:100%;background:{A['mark']};border-radius:{u}px'></div></div>")
        o.append(f"<div class='a t' style='left:{x}px;top:{y+h+C.G_S}px;width:{w}px;white-space:nowrap;overflow:hidden;text-overflow:ellipsis;{'' if j == 2 else f"color:{C.TERTIARY}"}'>{E(item['title'])}</div>")
    return y + h + C.G_S + C.TXT['body'][1]


def toggle(on):
    tw, th = 18*u, 10*u
    return (f"<span style='position:relative;display:inline-block;width:{tw}px;height:{th}px;border-radius:{th/2}px;flex:none;"
            f"background:{A['mark'] if on else 'rgba(255,255,255,.18)'}'><span style='position:absolute;top:{u}px;left:{tw-th+u if on else u}px;"
            f"width:{th-2*u}px;height:{th-2*u}px;border-radius:50%;background:{A['ink'] if on else C.SECONDARY}'></span></span>")


def settings_rows(o, x, y, w):
    for i, (k, on) in enumerate([('Autoplay next episode', True), ('Skip intros', False)]):
        o.append(f"<div class='a t' style='left:{x}px;top:{y+i*(C.BTN_H+C.G_S)}px;width:{w}px;height:{C.BTN_H}px;padding:0 {C.G_M}px;border-radius:{6*u}px;display:flex;align-items:center;background:{C.REST_FILL}'><span style='flex:1'>{k}</span>{toggle(on)}</div>")
    return y + 2*(C.BTN_H+C.G_S)


def day_pills(o, x, y):
    days = [('Mon', 1, True), ('Tue', 2, False), ('Wed', 3, True)]
    p = []
    for i, (d, n, has) in enumerate(days):
        sel = i == 2
        dot = f"<span style='display:inline-block;width:{2*u}px;height:{2*u}px;border-radius:50%;margin-left:{C.G_S}px;vertical-align:middle;background:{A['mark']};opacity:{1 if has else 0}'></span>"
        style = f"background:{A['tint']};color:{A['text']};font-weight:600" if sel else C.PILL_STYLE
        p.append(f"<div class=t style='height:{C.TAB_H}px;line-height:{C.TAB_H}px;padding:0 {C.G_M}px;border-radius:{C.TAB_H/2}px;{style}'>{d} {n}{dot}</div>")
    o.append(f"<div class=row style='left:{x}px;top:{y}px'>{''.join(p)}</div>")


def spinner(o, x, y):
    s = 10*u
    o.append(f"<div class=a style='left:{x}px;top:{y}px;width:{s}px;height:{s}px;border-radius:50%;border:{u}px solid rgba(255,255,255,.15);border-top-color:{A['mark']};border-right-color:{A['mark']}'></div>")
    o.append(f"<div class='a t' style='left:{x+s+C.G_S}px;top:{y+(s-C.TXT['body'][1])/2}px;color:{C.TERTIARY}'>Loading your library…</div>")


def menu(o, x, y, w):
    rows = [('English', 'Dolby Digital+ 5.1', True, False), ('English', 'Stereo, commentary', False, True), ('Spanish', 'Dolby Digital 5.1', False, False)]
    panel = C.P["menu"]
    rh = C.TOK["menu_detail_row_height"]
    h = panel["padding"]*2 + panel["header_height"] + len(rows)*rh
    o.append(f"<div class=a style='left:{x}px;top:{y}px;width:{w}px;height:{h}px;border-radius:{C.TOK["radius"]["panel"]}px;background:{C.color('surface.panel')}'>")
    o.append(f"<div class='a h' style='left:{C.G_S+C.G_M}px;top:{C.G_S+C.G_S/2}px'>Audio</div>")
    yy = panel["padding"] + panel["header_height"]
    for t, d, chosen, focus in rows:
        fg = f"color:{C.INK};font-weight:600" if focus else ""
        mark = (f"<span class=t style='width:{6*u}px;text-align:center;font-weight:700;color:{'#111' if focus else A['mark']}'>✓</span>" if chosen else "")
        o.append(f"<div class=a style='left:{C.G_S}px;top:{yy}px;width:{w-2*C.G_S}px;height:{rh}px;border-radius:{rh/2}px;{f'background:{C.FOCUSED_FILL};' if focus else ''}display:flex;align-items:center;padding:0 {C.G_M}px'>"
                 f"<div style='flex:1'><div class=t style='{fg}'>{t}</div><div class=cap style='color:{'#555' if focus else '#c8ccd2'}'>{d}</div></div>{mark}</div>")
        yy += rh
    o.append("</div>")
    return y + h


def backdrop_tile(o, x, y, w, h):
    o.append(f"<div class=a style='left:{x}px;top:{y}px;width:{w}px;height:{h}px;border-radius:{C.TOK["radius"]["panel"]}px;overflow:hidden;background:{C.PAGE_BG}'>"
             f"<div class=a style='inset:0;background:radial-gradient(120% 90% at 30% 20%,{A['backdrop']} 0,rgba(12,13,16,0) 70%)'></div>"
             f"<div class='a h' style='left:{C.G_L}px;top:{C.G_L}px'>Who's watching?</div>"
             f"<div class='a t' style='left:{C.G_L}px;top:{C.G_L+C.TXT['head'][1]+C.G_S}px;color:{C.SECONDARY}'>Sign-in and profile backdrop</div></div>")


def timeline(o, x, y, w, h):
    o.append(f"<div class=a style='left:{x}px;top:{y}px;width:{w}px;height:{h}px;border-radius:{C.TOK["radius"]["panel"]}px;overflow:hidden;background:linear-gradient(135deg,#6b7a8f,#c9b38a 55%,#2d3440)'>"
             f"<div class=a style='left:0;right:0;bottom:0;height:{h*0.7}px;background:linear-gradient(0deg,rgba(0,0,0,.75),rgba(0,0,0,0))'></div>")
    bx, bw, by = C.G_L, w - 2*C.G_L, h - C.G_L - 2*u
    o.append(f"<div class=a style='left:{bx}px;top:{by}px;width:{bw}px;height:{2*u}px;border-radius:{u}px;background:rgba(255,255,255,.3);box-shadow:0 0 0 {0.5*u}px rgba(0,0,0,.35)'>"
             f"<div style='width:42%;height:100%;border-radius:{u}px;background:{A['mark']}'></div></div>"
             f"<div class=a style='left:{bx+bw*0.42-3*u}px;top:{by-2*u}px;width:{6*u}px;height:{6*u}px;border-radius:50%;background:{C.WHITE};box-shadow:0 0 0 {u}px rgba(0,0,0,.35)'></div>"
             f"<div class='a cap' style='left:{bx}px;top:{by-C.G_S-C.TXT['cap'][1]}px;color:{C.WHITE}'>41:12</div>"
             f"<div class='a cap' style='right:{C.G_L}px;top:{by-C.G_S-C.TXT['cap'][1]}px;color:{C.WHITE}'>-57:30</div></div>")


def sheet():
    o = []
    topbar(o)
    ty = C.P["search"]["header_top"]
    title_size, title_line = C.text("page_title")
    o.append(f"<div class=a style='left:{C.L}px;top:{ty}px;height:{title_line}px;line-height:{title_line}px;font-size:{title_size}px;font-weight:700'>Favorites</div>")
    o.append(f"<div class=row style='right:{C.W-C.R}px;top:{ty}px'>{pill('Movies', 'selected')}{pill('Series', '')}{pill('Sort', '')}</div>")
    y = posters(o, ty + title_line + C.G_L)
    col = C.fl((C.R - C.L - 2*C.G_L) / 3)
    x1, x2, x3 = C.L, C.L + col + C.G_L, C.L + 2*(col + C.G_L)
    top = y + C.G_L
    yy = settings_rows(o, x1, top, col)
    day_pills(o, x1, yy + C.G_S)
    spinner(o, x1, yy + C.G_S + C.TAB_H + C.G_L)
    menu(o, x2, top, col)
    half = C.fl((C.B - top - C.G_M) / 2)
    backdrop_tile(o, x3, top, col, half)
    timeline(o, x3, top + half + C.G_M, col, half)
    return "".join(o)


def main():
    name = f"x-accent-{A['base'][1:]}"
    Path(name + ".html").write_text(f"<html><head><meta charset=utf-8><style>{C.css()}</style></head><body><div id=c style='background:{C.PAGE_BG}'>{sheet()}</div></body></html>", encoding="utf-8")
    ratios = {k: round(min(C.contrast(A[k], s) for s in C.SURFACES), 2) for k in ('text', 'mark')}
    print(name, A, "lowest contrast on the surfaces:", ratios, "ink on accent:", round(C.contrast(A['ink'], A['mark']), 2))


if __name__ == "__main__":
    main()
