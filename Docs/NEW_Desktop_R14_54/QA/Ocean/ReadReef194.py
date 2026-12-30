"""Read source-prefab defaults AND each scene instance's removal overrides.

Requires Python 3.9+ only. Pass the project's Assets directory. Output is input
to CheckReef194.ps1. This is deliberately specific to the ocean scene's YAML.
"""
from pathlib import Path
from collections import Counter
import json
import re
import sys


def objects(path):
    text = path.read_text(encoding="utf-8-sig")
    for block in text.split("--- !u!")[1:]:
        header, body = block.split("\n", 1)
        type_id, file_id, *_ = header.split()
        yield int(type_id), file_id.removeprefix("&"), body


def field(body, key):
    match = re.search(r"^  " + key + r": ([^\n]+)", body, re.M)
    if not match:
        raise ValueError(f"Missing field {key}")
    return match[1]


def ref(body, key):
    return re.search(r"fileID: (-?\d+)", field(body, key))[1]


def removal(body, key):
    rows = re.search(r"^    " + key + r":([^\n]*)(?:\n    - \{[^\n]+\})*", body, re.M)
    if not rows:
        raise ValueError(f"Missing {key}")
    return set(re.findall(r"fileID: (-?\d+)", rows[0]))


def inspect(assets):
    base = assets / "Davis3D/OceanEnvironmentPack/Prefabs"
    presets = {}
    for path in sorted(base.rglob("Prefab_*.prefab")):
        if not path.name.startswith(("Prefab_Kelp_", "Prefab_SeaSponge_Group_")):
            continue
        guid = re.search(r"^guid: (\w+)", Path(str(path) + ".meta").read_text(), re.M)[1]
        presets[guid] = list(objects(path))
    assert len(presets) == 7, "The project should supply all seven source prefabs"
    names, transforms, instances = {}, {}, []
    for kind, oid, body in objects(assets / "Scenes/Ocean_Tunnel_Track.unity"):
        if kind == 1 and "  m_Name:" in body:
            names[oid] = field(body, "m_Name")
        elif kind == 4 and "  m_GameObject:" in body:
            transforms[oid] = (ref(body, "m_GameObject"), ref(body, "m_Father"))
        elif kind == 1001:
            guid = re.search(r"guid: (\w+)", field(body, "m_SourcePrefab"))[1]
            if guid in presets:
                instances.append((guid, body))

    groups = Counter()
    for guid, body in instances:
        cells = re.search(r"m_TransformParent: \{fileID: (-?\d+)", body)[1]
        cell, top = transforms[cells]
        root, parent = transforms[top]
        assert names[cell].startswith("Corals_Cell_") and parent == "0"
        assert names[root] == "Ocean_Batch_CoralsAndShip"
        deleted = removal(body, "m_RemovedGameObjects")
        stripped = removal(body, "m_RemovedComponents")
        assert "m_AddedGameObjects: []" in body and "m_AddedComponents: []" in body
        properties = {(oid, path): val for oid, path, val in re.findall(
            r"target: \{fileID: (-?\d+),[^\n]+\n      propertyPath: (.+)\n      value: ([^\n]*)", body)}
        visible, lod, survivors, filters = {}, False, [], set()
        for kind, oid, data in presets[guid]:
            if oid in deleted or oid in stripped:
                continue
            if kind == 1:
                assert properties.get((oid, "m_IsActive"), field(data, "m_IsActive")) == "1"
                visible[oid] = properties.get((oid, "m_Name"), field(data, "m_Name"))
            elif kind in (23, 33, 205):
                go = ref(data, "m_GameObject")
                if go in deleted:
                    continue
                if kind == 205:
                    lod = True
                elif kind == 33:
                    assert ref(data, "m_Mesh") != "0"
                    filters.add(go)
                elif properties.get((oid, "m_Enabled"), field(data, "m_Enabled")) == "1":
                    survivors.append(go)
        assert len(survivors) == 1 and len(visible) == 2 and not lod
        oid = survivors[0]
        assert oid in filters
        groups[(names[root], visible[oid], lod)] += 1
    assert sum(groups.values()) == 917
    return [dict(root=r, name=n, lod=l, count=c) for (r, n, l), c in sorted(groups.items())]


if __name__ == "__main__":
    print(json.dumps(inspect(Path(sys.argv[1])), indent=2))
