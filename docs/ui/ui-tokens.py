# /// script
# requires-python = ">=3.12"
# dependencies = ["pyyaml"]
# ///
"""Resolve the Bale UI spec. The committed JSON uses nested sections and objects."""

import argparse
import ast
import json
import math
import operator
from pathlib import Path
import re
import sys

HERE = Path(__file__).resolve().parent
UNIT_LITERAL = re.compile(r"\b(\d+(?:\.\d+)?)u\b")
ARITHMETIC = {
    ast.Add: operator.add, ast.Sub: operator.sub, ast.Mult: operator.mul, ast.Div: operator.truediv,
}


def clamp(value, low, high):
    return min(max(value, low), high)


def repeat(value, count):
    """Produce an array of count copies of a numeric value."""
    return [value] * count


def menu_fit(heights, available, header, padding, divider, hint):
    """Fit whole rows plus the snapped half-height of the next row when capped."""
    chrome = header + 2 * padding
    full = sum(heights) + divider
    space = max(0, available - chrome)
    if full <= space:
        return dict(height=chrome + full, rows_height=full, whole_rows=len(heights), is_capped=False)

    whole = used = 0
    while whole + 1 < len(heights) and used + heights[whole] + hint(heights[whole + 1]) <= space:
        used += heights[whole]
        whole += 1
    rows = min(space, used + hint(heights[whole])) if heights else 0
    return dict(height=min(available, chrome + rows), rows_height=rows, whole_rows=whole, is_capped=True)


class Resolver:
    def __init__(self, platform):
        width, height = platform["canvas"]
        side, top = platform["safe"]
        self.step = platform["step"]
        self.names = dict(W=width, H=height, safe_side=side, safe_top_inset=top, step=self.step)
        self.calls = {
            "snap": self.snap, "floor": math.floor, "ceil": math.ceil, "min": min, "max": max,
            "clamp": clamp, "snap_unit": self.snap_unit, "at": operator.getitem, "fit": self.fit,
            "menu_fit": self.menu_fit, "card_menu": self.card_menu,
            "az_tops": self.az_tops, "repeat": repeat,
        }

    def snap(self, value):
        return math.floor(value / self.step) * self.step

    def snap_unit(self, value):
        """Round down to the design unit and then down to the platform step."""
        unit = self.names["u"]
        return self.snap(math.floor(value / unit) * unit)

    def fit(self, minimum, gap):
        """Fit as many minimum-width slots as possible, then fill and centre on the platform grid."""
        left = self.names["content_left"]
        span = self.names["content_width"]
        if minimum <= 0 or span < minimum or gap < 0:
            raise ValueError("fit needs a positive minimum that fits and a nonnegative gap")
        count = math.floor((span + gap) / (minimum + gap))
        width = self.snap((span - (count - 1) * gap) / count)
        pitch = width + gap
        start = left + self.snap((span - count * width - (count - 1) * gap) / 2)
        return dict(minimum_width=minimum, count=count, width=width, pitch=pitch,
                    left_positions=[start + i * pitch for i in range(count)])

    def menu_fit(self, heights, available, header, padding, divider):
        return menu_fit(heights, available, header, padding, divider, lambda height: self.snap(height / 2))

    def az_tops(self, count, band, lines):
        """Centred, snapped top for each possible A–Z highlight index."""
        tops = []
        for highlight in range(count):
            height = sum(lines[min(abs(index - highlight), len(lines) - 1)] for index in range(count))
            tops.append(self.snap(band["top"] + (band["bottom"] - band["top"] - height) / 2))
        return tops

    def card_menu(self, anchor, heights):
        """Place a card menu beside its anchor. Use the left side if the right side has no room."""
        left, top, width = anchor
        menu = self.names["menu"]
        safe_top, safe_bottom = self.names["safe_top"], self.names["safe_bottom"]
        available = safe_bottom - safe_top
        size = self.menu_fit(heights, available, 0, menu["padding"], 0)
        if size["is_capped"]:
            size = self.menu_fit(heights, available, menu["header_height"], menu["padding"], 0)
        right = self.snap(left + width + menu["card_gap"])
        before = self.snap(left - menu["card_gap"] - menu["width"])
        top = clamp(self.snap(top), safe_top, safe_bottom - size["height"])
        return dict(left=clamp(right if right <= menu["left"] else before,
                               self.names["content_left"], menu["left"]),
                    top=top, bottom=top + size["height"], width=menu["width"], **size)

    def expression(self, source):
        """Interpret only numeric syntax, dotted dictionary names and the listed built-ins."""
        expanded = UNIT_LITERAL.sub(r"snap(\1*u)", source)
        return self.evaluate(ast.parse(expanded, mode="eval").body, source)

    def evaluate(self, node, source):
        match node:
            case ast.Constant(value=value) if type(value) in (int, float) and math.isfinite(value):
                return value
            case ast.Name(id=name):
                return self.names[name]
            case ast.Attribute(value=base, attr=key):
                return self.evaluate(base, source)[key]
            case ast.UnaryOp(op=ast.USub(), operand=value):
                return -self.evaluate(value, source)
            case ast.UnaryOp(op=ast.UAdd(), operand=value):
                return self.evaluate(value, source)
            case ast.BinOp(left=left, op=op, right=right) if type(op) in ARITHMETIC:
                return ARITHMETIC[type(op)](self.evaluate(left, source), self.evaluate(right, source))
            case ast.Call(func=ast.Name(id=name), args=args, keywords=[]) if name in self.calls:
                return self.calls[name](*(self.evaluate(arg, source) for arg in args))
            case _:
                raise ValueError(f"Unsupported expression: {source}")

    def value(self, value, *, token=False):
        if isinstance(value, dict):
            return self.mapping(value, {}, token=token)
        if isinstance(value, list):
            return [self.value(item, token=token) for item in value]
        if isinstance(value, str):
            return self.expression(value)
        if type(value) in (int, float):
            return self.snap(value * self.names["u"]) if token else value
        raise ValueError(f"Unsupported value: {value!r}")

    def mapping(self, source, target, *, token=False):
        # Register containers before their children so a later leaf can read an earlier dotted name.
        for name, value in source.items():
            if isinstance(value, dict):
                target[name] = {}
                self.mapping(value, target[name], token=token)
            else:
                try:
                    target[name] = self.value(value, token=token)
                except (KeyError, ValueError, TypeError, ArithmeticError, SyntaxError) as error:
                    raise ValueError(f"{name}: {error}") from error
        return target

    def resolve(self, spec, platform_name):
        platform = spec["platforms"][platform_name]
        unit = self.expression(spec["unit"])
        self.names["u"] = unit
        result = dict(version=spec["version"], platform={"name": platform_name, **platform}, unit=unit,
                      colors=spec["colors"], accent=spec["accent"])
        for section in ("tokens", "derived", "pages"):
            self.mapping(spec[section], self.names, token=section == "tokens")
            result[section] = {key: self.names[key] for key in spec[section]}
        return result


def main():
    import yaml

    spec = yaml.safe_load((HERE / "ui-tokens.yaml").read_text(encoding="utf-8"))
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("platform", nargs="?", choices=["all", *spec["platforms"]], default="all")
    parser.add_argument("--check", action="store_true", help="fail if any selected JSON file needs regeneration")
    args = parser.parse_args()
    platforms = spec["platforms"] if args.platform == "all" else [args.platform]
    output = HERE / "tokens"
    stale = False
    for name in platforms:
        data = Resolver(spec["platforms"][name]).resolve(spec, name)
        encoded = (json.dumps(data, indent=2, sort_keys=True, allow_nan=False) + "\n").encode()
        path = output / f"ui-tokens.{name}.json"
        if args.check:
            if not path.is_file() or path.read_bytes() != encoded:
                print(f"{path.name} is out of date. Run uv run docs/ui/ui-tokens.py {name}", file=sys.stderr)
                stale = True
        else:
            output.mkdir(exist_ok=True)
            path.write_bytes(encoded)
    return int(stale)


if __name__ == "__main__":
    sys.exit(main())
