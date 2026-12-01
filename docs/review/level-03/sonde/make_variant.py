import json, sys
src, dst = sys.argv[1], sys.argv[2]
d = json.load(open(src))
P = d['props']
moves = {  # index: new position (tiles). Flush against the faces of the full walls.
  4: [14.1, 0.9],      # plant, living room top-right corner
  6: [18.5, 0.9],      # counter, kitchen top wall (0.1 left: only columns 18-19)
  7: [21.6, 0.9],      # stove
  8: [25.1, 0.9],      # fridge, into the corner (right wall too)
  10: [19.6, 7.25],    # chair under the table (bottom left): row 7 only
  11: [21.4, 7.25],    # chair (bottom right)
  15: [35.0, 0.9],     # bar counter, bar top wall
  16: [38.1, 6.4],     # arcade, bar right wall
  17: [38.1, 7.6],     # arcade
  18: [26.9, 9.1],     # plant, bar bottom-left corner
  21: [0.9, 10.9],     # plant, lobby top-left corner
  22: [14.1, 10.9],    # plant, lobby top-right corner
  24: [20.0, 12.5],    # bathtub, bathroom right wall
  34: [38.1, 17.1],    # plant, offices bottom-right corner
  36: [37.55, 18.95],  # dumpster, street top-right corner
}
for i, pos in moves.items():
    P[i]['position'] = pos
json.dump(d, open(dst, 'w'), indent=1)
print(len(moves), 'props moved')
