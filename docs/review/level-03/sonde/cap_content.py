import json, sys, shutil, os
src_content, dst, px, py = sys.argv[1], sys.argv[2], float(sys.argv[3]), float(sys.argv[4])
actors = json.loads(sys.argv[5]) if len(sys.argv) > 5 else []
if os.path.exists(dst): shutil.rmtree(dst)
shutil.copytree(src_content, dst)
p = os.path.join(dst, 'Base', 'levels', 'demo.json')
d = json.load(open(p))
d['player']['position'] = [px, py]
d['actors'] = actors
d['objectives'] = [{"type": "reachZone", "zone": "far", "textKey": "objective.eliminateAll"}]
d.setdefault('zones', {})['far'] = {"x": 0, "y": 0, "width": 1, "height": 1}
json.dump(d, open(p, 'w'), indent=1)
