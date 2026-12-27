"""The order for the king's banner on the inner gatehouse (the map skill: a flag's picture comes from Codex, its waving from the game's code).

    python flags.py <folder>     writes <folder>/prompts/banner.txt and <folder>/jobs.json; paint.py hands it to Codex, twice (_a, _b)

The folder also needs ref/finish.png: concept A (A_over_1), for the blue of its roofs and pennants and for the finish.
The banner hangs in two lengths one above the other, 5.4 m wide and 3.95 m high each: the upper half of the picture is the upper length.
banner_texture.py cuts the cloth out of the picture and makes the game's texture of it.
"""

import json
import os
import sys

ORDER = """A flat texture picture for a cheerful party game: the front of ONE long royal banner of thick, smooth woven cloth.

Image 1 is the castle in the game where the banner hangs. Take from it the blue (the two roofs and their little flags) and how plain, big and clean every shape is. Nothing else from it.

THE PICTURE: portrait format, 2:3. The cloth itself fills the WHOLE picture: its left, right, top and bottom edges are the edges of the picture. Seen exactly from the front, perfectly flat and straight, like a scan. There is nothing around it.

THE CLOTH
- One even royal blue, about #2F55C8, right up to all four edges of the picture.
- One plain ivory band, about #EFE6D2, as wide as a twentieth of the picture's width, runs all round as a rectangle, a little inside the edges, so that a strip of blue as wide as the band stays outside it.
- In the middle of the UPPER half: one big plain ivory king's crown, as in a chess set, with five short blunt points and one short thick cross on top. It is half as wide as the picture.
- In the middle of the LOWER half: one big plain ivory chess rook, a round tower with a broad foot and three blunt battlements. It is as big as the crown.
- Exactly half way down, between crown and rook, only plain blue: nothing touches or crosses the middle line.
- Both signs are single flat shapes of sewn-on cloth with soft round corners, one colour, no lines inside them, no outline, no shading.

LIGHT: none. No folds, no wrinkles, no shadows, no highlights, no gradient, no vignette: the game makes them itself. Only a very faint, fine, even weave may be seen.

RULES
- No pole, no rope, no rings, no fringe, no tassels, no wall, no background, no border of another colour, no text, no numbers.
- No gold, no stains, no wear, no pattern.
"""

if __name__ == "__main__":
    folder = sys.argv[1]
    os.makedirs(os.path.join(folder, "prompts"), exist_ok=True)
    with open(os.path.join(folder, "prompts", "banner.txt"), "w", encoding="utf-8", newline="\n") as f:
        f.write(ORDER)
    jobs = {f"banner_{take}": {"prompt": "prompts/banner.txt", "refs": ["ref/finish.png"], "shape": "Portrait format, 2:3."} for take in "ab"}
    with open(os.path.join(folder, "jobs.json"), "w", encoding="utf-8") as f:
        json.dump(jobs, f, indent=1)
