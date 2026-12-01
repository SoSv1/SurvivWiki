"""Download pictures of the creatures listed in Data/creatures.json from the Don't Starve Wiki.

Run from the project folder:

    python Tools/fetch-creature-images.py

Each creature's "image" is a file name on the wiki. The picture is saved, scaled to
160px wide, as wwwroot/images/creatures/<slug>.png, where slug is the creature name
in lower case with dashes. Pictures already on disk are not downloaded again.

Game artwork (c) Klei Entertainment, taken from https://dontstarve.wiki.gg
and used here for a course project.
"""

import json
import re
import sys
import time
import urllib.parse
import urllib.request
from pathlib import Path

API = "https://dontstarve.wiki.gg/api.php"
USER_AGENT = "Mozilla/5.0 (compatible; course-project-icon-fetcher)"
WIDTH = 160

ROOT = Path(__file__).resolve().parent.parent
DATA = ROOT / "Data" / "creatures.json"
OUTPUT = ROOT / "wwwroot" / "images" / "creatures"


def get(url):
    request = urllib.request.Request(url, headers={"User-Agent": USER_AGENT})
    with urllib.request.urlopen(request, timeout=30) as response:
        return response.read()


def slug(name):
    return re.sub(r"[^a-z0-9]+", "-", name.lower()).strip("-")


def main():
    creatures = json.loads(DATA.read_text(encoding="utf-8"))["creatures"]
    OUTPUT.mkdir(parents=True, exist_ok=True)

    wanted = {f"File:{c['image']}": c["name"] for c in creatures if c.get("image")}
    query = urllib.parse.urlencode({
        "action": "query", "format": "json", "prop": "imageinfo",
        "iiprop": "url", "iiurlwidth": WIDTH, "titles": "|".join(wanted),
    })
    data = json.loads(get(f"{API}?{query}"))["query"]
    renamed = {change["to"]: change["from"] for change in data.get("normalized", [])}

    saved, missing = 0, []
    for page in data["pages"].values():
        title = renamed.get(page["title"], page["title"])
        name = wanted.get(title)
        info = page.get("imageinfo")
        if not name:
            continue
        if not info:
            missing.append(name)
            continue
        target = OUTPUT / f"{slug(name)}.png"
        if not target.exists():
            target.write_bytes(get(info[0].get("thumburl") or info[0]["url"]))
            saved += 1
            time.sleep(0.05)

    print(f"{saved} pictures downloaded into {OUTPUT}.")
    if missing:
        print("No picture on the wiki for: " + ", ".join(sorted(missing)))
    return 0


if __name__ == "__main__":
    sys.exit(main())
