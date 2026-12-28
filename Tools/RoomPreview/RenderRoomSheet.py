"""Draws a sheet of room pictures from the shapes RoomPreview wrote. Needs Pillow.

    dotnet run --project Tools/RoomPreview -- Tools/RoomPreview/NewRooms.txt /tmp/rooms.json
    python3 Tools/RoomPreview/RenderRoomSheet.py /tmp/rooms.json LookTests/m5-art/NewRoomsPreview.png 0,5 1 3 4 2,6 7,12 8 10 11 9,13

Each argument after the picture's path is one row of the sheet: the rooms' places in the list, from 0.
The shapes and colours are the game's own; the shader, the tower around the room and movement are not here.
"""
import json
import sys
from PIL import Image, ImageDraw

SCALE, SUPER, GAP = 200, 2, 14


def draw(room):
    s = SCALE * SUPER
    width, height = int(room['width'] * s), int(1.36 * s)
    image = Image.new('RGB', (width, height), (30, 34, 46))
    pen = ImageDraw.Draw(image)
    backwards = 0
    for key in ('tris', 'people'):
        for r, g, b, x0, y0, x1, y1, x2, y2 in room[key]:
            # Every triangle the builder makes turns the same way; one that does not would vanish in the game.
            if (x1 - x0) * (y2 - y0) - (x2 - x0) * (y1 - y0) > 1e-7:
                backwards += 1
            pen.polygon([(x0 * s, height - (y0 + 0.02) * s), (x1 * s, height - (y1 + 0.02) * s), (x2 * s, height - (y2 + 0.02) * s)], fill=(r, g, b))
    if backwards:
        print('%s: %d triangles face away from the camera' % (room['id'], backwards))
    return image.resize((width // SUPER, height // SUPER), Image.LANCZOS)


def main():
    rooms = json.load(open(sys.argv[1]))
    rows = [[draw(rooms[int(i)]) for i in spec.split(',')] for spec in sys.argv[3:]]
    width = max(sum(i.width for i in row) + GAP * (len(row) + 1) for row in rows)
    height = sum(row[0].height + GAP for row in rows) + GAP
    sheet = Image.new('RGB', (width, height), (18, 20, 28))
    y = GAP
    for row in rows:
        x = GAP
        for image in row:
            sheet.paste(image, (x, y))
            x += image.width + GAP
        y += row[0].height + GAP
    sheet.save(sys.argv[2])


if __name__ == '__main__':
    main()
