"""Turns the approved art in docs/design/launcher/art into WPF drawings. Run it again when an SVG changes.

    python svg-to-xaml.py
"""
import pathlib
import xml.etree.ElementTree as ET

HERE = pathlib.Path(__file__).resolve().parent
ART = HERE.parents[2] / "docs" / "design" / "launcher" / "art"
SVG = "{http://www.w3.org/2000/svg}"
INK, WHITE = "#0e3f4c", "#ffffff"
KNOWN = {"fill", "stroke", "stroke-width", "stroke-linecap", "stroke-linejoin", "stroke-dasharray", "opacity", "id", "data-name"}


def number(text):
    return f"{float(text):g}"


def geometry(shape):
    """The shape as WPF path data, and the attributes that describe it."""
    kind = shape.tag.replace(SVG, "")
    a = shape.attrib
    if kind == "path":
        return a["d"], {"d"}
    if kind in ("polygon", "polyline"):
        points = a["points"].split()
        return "M" + " L".join(points) + (" Z" if kind == "polygon" else ""), {"points"}
    if kind == "line":
        return f"M{a['x1']},{a['y1']} L{a['x2']},{a['y2']}", {"x1", "y1", "x2", "y2"}
    if kind == "rect":
        x, y, w, h = (float(a[k]) for k in ("x", "y", "width", "height"))
        return f"M{x:g},{y:g} H{x + w:g} V{y + h:g} H{x:g} Z", {"x", "y", "width", "height"}
    if kind == "circle":
        x, y, r = (float(a[k]) for k in ("cx", "cy", "r"))
        return f"M{x - r:g},{y:g} A{r:g},{r:g} 0 1 1 {x + r:g},{y:g} A{r:g},{r:g} 0 1 1 {x - r:g},{y:g} Z", {"cx", "cy", "r"}
    raise ValueError(f"No conversion for <{kind}>")


def drawing(shape, recolor):
    data, used = geometry(shape)
    unknown = set(shape.attrib) - used - KNOWN
    if unknown:
        raise ValueError(f"Unknown attributes {unknown}")
    color = lambda name: recolor.get(shape.get(name), shape.get(name))
    fill, stroke, opacity = color("fill"), color("stroke"), shape.get("opacity")
    brush = f' Brush="{fill}"' if fill and fill != "none" else ""
    if not stroke or stroke == "none":
        text = f'<GeometryDrawing{brush} Geometry="{data}" />'
    else:
        width = float(shape.get("stroke-width", 1))
        caps = {"round": "Round", "butt": "Flat", "square": "Square"}[shape.get("stroke-linecap", "butt")]
        join = {"round": "Round", "miter": "Miter", "bevel": "Bevel"}[shape.get("stroke-linejoin", "miter")]
        pen = f'Brush="{stroke}" Thickness="{width:g}" StartLineCap="{caps}" EndLineCap="{caps}" LineJoin="{join}"'
        dashes = shape.get("stroke-dasharray")
        if dashes:
            # WPF counts dashes in line widths.
            lengths = " ".join(f"{float(d) / width:g}" for d in dashes.replace(",", " ").split())
            pen += f' DashCap="{caps}"><Pen.DashStyle><DashStyle Dashes="{lengths}" /></Pen.DashStyle></Pen>'
        else:
            pen += " />"
        text = f'<GeometryDrawing{brush} Geometry="{data}"><GeometryDrawing.Pen><Pen {pen}</GeometryDrawing.Pen></GeometryDrawing>'
    return f'<DrawingGroup Opacity="{opacity}">{text}</DrawingGroup>' if opacity else text


def image(file, key, recolor=()):
    root = ET.parse(ART / file).getroot()
    width, height = root.get("width"), root.get("height")
    lines = [f'    <DrawingImage x:Key="{key}" po:Freeze="True">', "        <DrawingImage.Drawing>",
             f'            <DrawingGroup ClipGeometry="M0,0 H{width} V{height} H0 Z">',
             # The empty shape keeps the picture at its full size.
             f'                <GeometryDrawing Brush="Transparent" Geometry="M0,0 H{width} V{height} H0 Z" />']
    for element in root.iter():
        if element.tag in (f"{SVG}svg", f"{SVG}title", f"{SVG}g"):
            continue
        lines.append("                " + drawing(element, dict(recolor)))
    return lines + ["            </DrawingGroup>", "        </DrawingImage.Drawing>", "    </DrawingImage>"]


def write(name, images):
    head = ['<!-- Made by svg-to-xaml.py. Do not edit. -->',
            '<ResourceDictionary xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation"',
            '                    xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml"',
            '                    xmlns:po="http://schemas.microsoft.com/winfx/2006/xaml/presentation/options"',
            '                    xmlns:mc="http://schemas.openxmlformats.org/markup-compatibility/2006" mc:Ignorable="po">']
    lines = head + [line for one in images for line in one] + ["</ResourceDictionary>", ""]
    (HERE / name).write_text("\n".join(lines), encoding="utf-8", newline="\n")
    print(name, len(lines), "lines")


icons = sorted(p.stem[5:] for p in ART.glob("icon-*.svg"))
write("Icons.xaml", [image(f"icon-{i}.svg", f"Icon.{i}") for i in icons])
write("IconsWhite.xaml", [image(f"icon-{i}.svg", f"IconWhite.{i}", {INK: WHITE}.items()) for i in icons])
write("People.xaml", [image("mark.svg", "Mark"), image("portrait-host.svg", "Portrait.host"), image("portrait-friend.svg", "Portrait.friend")])
for scene in sorted(p.stem[6:] for p in ART.glob("scene-*.svg")):
    write(f"Scene.{scene}.xaml", [image(f"scene-{scene}.svg", f"Scene.{scene}")])
