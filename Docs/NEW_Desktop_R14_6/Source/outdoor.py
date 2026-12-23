from pathlib import Path
import math,struct,numpy as np
from collections import Counter
X, Y, Z = np.eye(3)
DOWN = (0, -1, 0)
rng = np.random.default_rng(113611)
stats = Counter()
groups = {}


def unit(v):
    return v / max(1e-8, np.linalg.norm(v))


class Mesh:
    def __init__(self):
        self.vertices = []
        self.triangles = []

    def patch(self, positions, faces, material):
        positions = np.array(positions)
        faces = np.array(faces)
        p = positions[faces]
        normal = np.cross(p[:, 1] - p[:, 0], p[:, 2] - p[:, 0])
        smooth = np.zeros_like(positions)
        for corner in range(3):
            np.add.at(smooth, faces[:, corner], normal)
        smooth /= np.maximum(np.linalg.norm(smooth, axis=1, keepdims=True), 1e-8)
        values = np.broadcast_to(np.asarray(material), (len(positions), 1)) if np.isscalar(material) else np.asarray(material).reshape(-1, 1)
        self.triangles.extend(faces + len(self.vertices))
        self.vertices.extend(np.column_stack((positions, smooth, values)))

    def face(self, positions, material):
        self.patch(positions, [(0, j, j + 1) for j in range(1, len(positions) - 1)], material)

    def box(self, p, w, h, d, c, axes=(X, Y, Z)):
        p = np.asarray(p)
        a, b, l = np.asarray(axes) * np.array([w, h, d])[:, None] * .5
        for u, v, k in [(a, b, l), (b, l, a), (l, a, b)]:
            for s in [-1, 1]:
                q = p + k * s
                self.face([q-u-v*s, q+u-v*s, q+u+v*s, q-u+v*s], c)

    def rings(self, rings, material, cap=False):
        sides = len(rings[0])
        faces = []
        for ring in range(len(rings)-1):
            for i in range(sides):
                a = ring * sides + i
                b = ring * sides + (i+1) % sides
                faces.extend(((a, a+sides, b), (b, a+sides, b+sides)))
        if cap:
            first = (len(rings)-1)*sides
            faces.extend((first, first+i+1, first+i) for i in range(1,sides-1))
        self.patch(np.concatenate(rings), faces, material)

    def branch(self, points, widths, c=10.35, sides=6):
        axis = unit(points[-1] - points[0])
        a = unit(np.cross(axis, X if abs(axis[0]) < .8 else Z))
        b = np.cross(a, axis)
        angle = np.arange(sides) * (math.tau / sides)
        rim = np.cos(angle[:, None]) * a + np.sin(angle[:, None]) * b
        self.rings([p + r * rim for p, r in zip(points, widths)], c, cap=True)

    def lobe(self, center, radii, c, sides=12, levels=6):
        theta = np.arange(sides) * math.tau / sides
        phase, turn = rng.uniform(0, math.tau, 2)
        rings, tones = [], []
        for latitude in np.linspace(-1.55, 1.55, levels):
            a = theta + turn
            ripple = 1 + .14 * np.sin(a*3+latitude*4+phase) + .08 * np.sin(a*5-latitude*3)
            r = math.cos(latitude) * ripple
            height = math.sin(latitude) + .098*r*np.sin(a*2+phase)
            rings.append(center + np.column_stack((r*np.cos(a), height, r*np.sin(a)))*radii)
            tones.extend(c + .16 + .44*(height+1)*.5 + .13*np.cos(a+phase))
        self.rings(rings, tones, cap=True)

    def save(self, stream, kind):
        vertices = np.asarray(self.vertices, '<f4')
        indices = np.asarray(self.triangles, '<i4')
        assert 3 <= len(vertices) < 65536 and indices.size <= 400000
        stream.write(struct.pack('<iii', kind, len(vertices), indices.size))
        stream.write(vertices.tobytes())
        stream.write(indices.tobytes())
