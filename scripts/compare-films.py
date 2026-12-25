"""Compares what the step `film <name>` recorded in the host and the client copy.

    python scripts/compare-films.py visit            numbers
    python scripts/compare-films.py visit --video    numbers, and visit.mp4 with both pictures side by side

Both copies write the time of the shared stage clock, so equal times show the same moment.
"""
import bisect
import collections
import csv
import io
import os
import pathlib
import statistics
import subprocess
import sys

PROFILES = pathlib.Path(os.environ["LOCALAPPDATA"]) / "TphCoop" / "profiles"
PICTURES_PER_SECOND = 12


def load(role, name):
    people = collections.defaultdict(list)
    with open(PROFILES / role / "film" / name / "people.csv", encoding="utf-8") as file:
        for row in csv.DictReader(file):
            people[int(row["id"])].append(row)
    return people


def compare(host, client):
    """Yields for every line of the client the host's line before and after the same moment."""
    for person, lines in sorted(client.items()):
        theirs = host.get(person, [])
        times = [float(line["time"]) for line in theirs]
        for line in lines:
            i = bisect.bisect_right(times, float(line["time"]))
            if 0 < i < len(times):
                yield person, line, theirs[i - 1], theirs[i]


def distance(line, before, after, prefix):
    span = float(after["time"]) - float(before["time"])
    part = (float(line["time"]) - float(before["time"])) / span if span else 0
    between = [float(before[prefix + axis]) + (float(after[prefix + axis]) - float(before[prefix + axis])) * part
               for axis in "xyz"]
    return sum((float(line[prefix + axis]) - value) ** 2 for axis, value in zip("xyz", between)) ** 0.5


def report(host, client):
    print(f"{len(host)} people on the host, {len(client)} on the client, "
          f"only on one side: {sorted(set(host) ^ set(client))}")
    far = {"": [], "body": []}
    wrong, streak, total = collections.Counter(), {}, 0
    longest = []
    for person, line, before, after in compare(host, client):
        total += 1
        for prefix, values in far.items():
            if prefix and "0" in (line["seen"], before["seen"], after["seen"]):
                continue  # Unity does not move the body of somebody whom the camera cannot see.
            values.append((distance(line, before, after, prefix), person, line["time"], line["graph"]))
        for field in ("graph", "state", "item", "shown", "extras"):
            key = (person, field)
            if line[field] in (before[field], after[field]):
                if key in streak:
                    start, last, what = streak.pop(key)
                    longest.append((last - start, person, field, start, what))
            else:
                wrong[field] += 1
                start = streak.get(key, (float(line["time"]),))[0]
                what = f"{before['extras']} / {line['extras']}" if field == "extras" else f"{before['graph']} / {line['graph']} {line['state']}"
                streak[key] = (start, float(line["time"]), what)
    longest += [(last - start, key[0], key[1], start, what) for key, (start, last, what) in streak.items()]
    for person in sorted(set(host) & set(client)):
        for what, k in (("came", 0), ("left", -1)):
            times = [float(film[person][k]["time"]) for film in (host, client)]
            edges = [(min if k == 0 else max)(float(lines[k]["time"]) for lines in film.values()) for film in (host, client)]
            late = times[1] - times[0]
            if abs(late) > 0.3 and all(abs(time - edge) > 1.5 for time, edge in zip(times, edges)):
                print(f"person {person} {what} {late:+.1f} s later on the client")
    if not total:
        sys.exit("The two films have no moment in common.")
    print(f"{total} moments compared")
    for prefix, values in far.items():
        meters = sorted(value[0] for value in values)
        print(f"{prefix or 'place'}: middle {statistics.median(meters) * 100:.1f} cm, "
              f"99% below {meters[int(len(meters) * 0.99)] * 100:.0f} cm, farthest {meters[-1]:.2f} m")
        worst = {}
        for value, person, time, graph in values:
            worst[graph] = max(worst.get(graph, (0,)), (value, person, time))
        for graph, (value, person, time) in sorted(worst.items(), key=lambda pair: pair[1], reverse=True)[:8]:
            print(f"   {value:.2f} m  person {person} at {time} in {graph}")
    for field in ("graph", "state", "item", "shown", "extras"):
        print(f"{field}: {wrong[field]} different ({wrong[field] / total:.2%})")
    print("longest differences:")
    for seconds, person, field, start, what in sorted(longest, reverse=True)[:12]:
        print(f"   {seconds:.1f} s  person {person}, {field} from {start:.1f}: {what}")


def nearest(moments, moment):
    i = bisect.bisect_left(moments, moment)
    return min(range(max(0, i - 1), min(i + 1, len(moments))), key=lambda k: abs(moments[k] - moment))


def video(name):
    """Shows for every moment the picture of each copy that is closest to it. Needs Pillow and ffmpeg."""
    from concurrent.futures import ThreadPoolExecutor
    from PIL import Image

    films = []
    for role in ("host", "client"):
        pictures = sorted((PROFILES / role / "film" / name).glob("*.jpg"))
        films.append((pictures, [int(path.stem) for path in pictures]))
    start, end = (choose(film[1][k] for film in films) for choose, k in ((max, 0), (min, -1)))

    def pair(moment):
        both = Image.new("RGB", (1920, 540))
        for x, (pictures, moments) in zip((0, 960), films):
            both.paste(Image.open(pictures[nearest(moments, moment)]).resize((960, 540)), (x, 0))
        data = io.BytesIO()
        both.save(data, "JPEG", quality=88)
        return data.getvalue()

    target = PROFILES / f"{name}.mp4"
    encoder = subprocess.Popen(
        ["ffmpeg", "-loglevel", "error", "-y", "-f", "image2pipe", "-vcodec", "mjpeg", "-r", str(PICTURES_PER_SECOND), "-i", "-",
         "-pix_fmt", "yuv420p", "-preset", "veryfast", str(target)], stdin=subprocess.PIPE)
    moments = range(start, end, 1000 // PICTURES_PER_SECOND)
    with ThreadPoolExecutor(8) as pool:
        for i in range(0, len(moments), 200):
            for data in pool.map(pair, moments[i:i + 200]):
                encoder.stdin.write(data)
    encoder.stdin.close()
    if encoder.wait():
        sys.exit("ffmpeg failed.")
    print(target)


if __name__ == "__main__":
    report(load("host", sys.argv[1]), load("client", sys.argv[1]))
    if "--video" in sys.argv:
        video(sys.argv[1])
