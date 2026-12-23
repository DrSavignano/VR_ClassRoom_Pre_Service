#!/usr/bin/env python3
"""Generates the box-built furniture for the room setup mode as Unity assets (prefabs, materials,
icons, factories, menu items). Run from the repo root:  python3 Tools/AssetGen/generate_furniture.py
Every object is built from boxes: (x0, y0, z0, x1, y1, z1, material) in meters, pivot on the floor,
front of the piece toward +z. Re-running rewrites the same files with the same GUIDs."""
import hashlib, math, os, re
from PIL import Image, ImageDraw

ROOT = os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..', 'Assets')
ROOT = os.path.normpath(ROOT)
PREFABS = 'RoomSetup/Prefabs/Furniture'
MATS = 'RoomSetup/Materials/Furniture'
ICONS = 'RoomSetup/Textures/Icons'
FACT = 'Scripts/Factory/Factories'
ITEMS = 'Resources/RoomSetupItems'

# Existing assets the prefabs reuse (same as the other placable furniture).
S = dict(item='45f3552dc7405524ea9e57d6bbf62535', body='a4017b1c58527b142ae560790cbbc6b0',
         light='9bd963a102fdc1e4aa3e83a7a197da5e', safe='0b8a76cd159edd5439906afc93b080e7',
         rec='de293c96cac008c479c2b7545bae0edf', play='d4a12d0ecf051f74e9ae4b6093b3eb92',
         factory='b921ce8fb29a1c24088af473b1deaad2', itemso='42e495b646716534f8fae912fd92e858',
         pos='d6ee1268c594bbc4c9fac1a042879b00', neg='3fc3f1bacbc0e034586944bd6d4ab684')

COLORS = {  # name: (r, g, b, glossiness)
    'Oak': (0.72, 0.52, 0.30, .25), 'Walnut': (0.36, 0.22, 0.13, .3), 'White': (0.92, 0.92, 0.9, .35),
    'Steel': (0.55, 0.57, 0.6, .6), 'Black': (0.1, 0.1, 0.11, .3), 'Blue': (0.17, 0.35, 0.65, .15),
    'Red': (0.7, 0.2, 0.18, .15), 'Green': (0.2, 0.5, 0.3, .15), 'Yellow': (0.9, 0.72, 0.2, .15),
    'Screen': (0.05, 0.08, 0.12, .8)}

def guid(key):
    return hashlib.md5(('vrclass-furniture/' + key).encode()).hexdigest()

def fid(key):
    return int(hashlib.md5(('fid/' + key).encode()).hexdigest()[:15], 16)

def box(x, y, z, w, h, d, m):  # centered footprint helper: x,z center, y bottom
    return (x - w / 2, y, z - d / 2, x + w / 2, y + h, z + d / 2, m)

def legs(w, d, h, t, m, inset=0.04):
    return [box(sx * (w / 2 - inset - t / 2), 0, sz * (d / 2 - inset - t / 2), t, h, t, m) for sx in (-1, 1) for sz in (-1, 1)]

def chair(w, d, seat_h, back_h, mseat, mframe, arms=False, name_t=0.05):
    p = legs(w, d, seat_h, name_t, mframe, 0.02)
    p.append(box(0, seat_h, 0, w, 0.05, d, mseat))
    p.append(box(0, seat_h + 0.05, -d / 2 + 0.025, w, back_h, 0.05, mseat))
    if arms:
        for s in (-1, 1):
            p.append(box(s * (w / 2 - 0.03), seat_h + 0.05, 0, 0.06, 0.22, d, mseat))
    return p

def desk(w, d, h, mtop, mleg, drawers=None, thick=0.04):
    p = [box(0, h - thick, 0, w, thick, d, mtop)]
    if drawers:
        for s in (drawers,):
            p.append(box(s * (w / 2 - 0.25), 0.05, 0, 0.5, h - thick - 0.05, d - 0.06, mleg))
            for k in range(3):
                p.append(box(s * (w / 2 - 0.25), 0.1 + k * (h - 0.2) / 3, d / 2 - 0.02, 0.4, (h - 0.3) / 3, 0.02, 'Steel'))
        other = -drawers
        p += [box(other * (w / 2 - 0.05), 0, sz * (d / 2 - 0.05), 0.05, h - thick, 0.05, mleg) for sz in (-1, 1)]
    else:
        p += legs(w, d, h - thick, 0.05, mleg, 0.03)
    return p

def shelves(w, d, h, n, mbody, mback='Walnut'):
    t = 0.03
    p = [box(-w / 2 + t / 2, 0, 0, t, h, d, mbody), box(w / 2 - t / 2, 0, 0, t, h, d, mbody),
         box(0, 0, -d / 2 + 0.01, w, h, 0.02, mback), box(0, 0, 0, w, t, d, mbody), box(0, h - t, 0, w, t, d, mbody)]
    for k in range(1, n):
        p.append(box(0, k * (h - t) / n, 0, w - 2 * t, t, d - 0.02, mbody))
    return p

def books(w, d, h, n, shelf_levels, colors):
    out, t = [], 0.03
    for k in range(shelf_levels):
        y = t + k * (h - t) / n
        x = -w / 2 + 0.06
        i = 0
        while x < w / 2 - 0.12:
            bw = 0.03 + 0.012 * ((i * 7) % 4)
            bh = 0.18 + 0.04 * ((i * 5 + k) % 4)
            out.append(box(x + bw / 2, y, 0, bw, min(bh, (h - t) / n - 0.05), d * 0.6, colors[(i + k) % len(colors)]))
            x += bw + 0.005; i += 1
    return out

ITEM_DEFS = [
    # (id, name, category, parts)
    ('Stool', 'Stool', 'Chairs',
     [box(0, 0.42, 0, 0.36, 0.05, 0.36, 'Oak')] + legs(0.36, 0.36, 0.42, 0.04, 'Walnut', 0.02) +
     [box(0, 0.2, 0.0, 0.3, 0.02, 0.02, 'Walnut'), box(0, 0.2, 0, 0.02, 0.02, 0.3, 'Walnut')]),
    ('Armchair', 'Armchair', 'Chairs',
     [box(0, 0.0, 0, 0.8, 0.18, 0.78, 'Black'), box(0, 0.18, 0.05, 0.56, 0.2, 0.62, 'Blue'),
      box(0, 0.18, -0.34, 0.8, 0.62, 0.1, 'Blue'), box(-0.36, 0.18, 0.0, 0.1, 0.36, 0.78, 'Blue'),
      box(0.36, 0.18, 0.0, 0.1, 0.36, 0.78, 'Blue')]),
    ('Bench', 'Bench', 'Chairs',
     [box(0, 0.42, 0, 1.4, 0.05, 0.4, 'Oak')] + [box(s * 0.62, 0, 0, 0.06, 0.42, 0.36, 'Steel') for s in (-1, 1)] +
     [box(0, 0.2, 0, 1.2, 0.03, 0.05, 'Steel')]),
    ('TabletArmChair', 'Tablet Arm Chair', 'Chairs',
     chair(0.46, 0.46, 0.44, 0.34, 'Yellow', 'Steel') + [box(0.28, 0.66, 0.04, 0.5, 0.03, 0.4, 'Oak'), box(0.28, 0.44, 0.04, 0.04, 0.22, 0.04, 'Steel')]),
    ('FoldingChair', 'Folding Chair', 'Chairs',
     chair(0.42, 0.42, 0.45, 0.3, 'Green', 'Black', name_t=0.03)),
    ('TeacherDesk', 'Teacher Desk', 'Tables', desk(1.6, 0.8, 0.76, 'Walnut', 'Oak', drawers=1)),
    ('LongTable', 'Long Table', 'Tables', desk(2.4, 0.8, 0.74, 'Oak', 'Steel')),
    ('Lectern', 'Lectern', 'Tables',
     [box(0, 0, 0, 0.5, 1.05, 0.4, 'Walnut'), box(0, 1.05, 0.02, 0.62, 0.05, 0.5, 'Oak'), box(0, 0.7, 0.2, 0.5, 0.35, 0.02, 'Walnut')]),
    ('ComputerDesk', 'Computer Desk', 'Tables',
     desk(1.2, 0.65, 0.74, 'White', 'Steel') +
     [box(0, 0.74, -0.15, 0.55, 0.34, 0.03, 'Screen'), box(0, 0.74, -0.15, 0.1, 0.12, 0.08, 'Black'), box(0, 0.74, 0.12, 0.42, 0.02, 0.14, 'Black'),
      box(0.45, 0.0, -0.1, 0.2, 0.42, 0.4, 'Black')]),
    ('LowReadingTable', 'Low Reading Table', 'Tables', desk(1.2, 0.8, 0.5, 'Red', 'Oak')),
    ('Bookshelf', 'Bookshelf', 'Storage',
     shelves(0.9, 0.3, 1.8, 5, 'Walnut') + books(0.9, 0.3, 1.8, 5, 5, ['Red', 'Blue', 'Green', 'Yellow', 'White'])),
    ('StorageCabinet', 'Storage Cabinet', 'Storage',
     [box(0, 0, 0, 0.9, 1.9, 0.45, 'Steel'), box(-0.225, 0.05, 0.235, 0.4, 1.8, 0.02, 'White'), box(0.225, 0.05, 0.235, 0.4, 1.8, 0.02, 'White'),
      box(-0.05, 0.95, 0.26, 0.03, 0.2, 0.03, 'Black'), box(0.05, 0.95, 0.26, 0.03, 0.2, 0.03, 'Black')]),
]

def w(path, text):
    full = os.path.join(ROOT, path)
    os.makedirs(os.path.dirname(full), exist_ok=True)
    open(full, 'w', newline='\n').write(text)

def meta(path, g, importer='NativeFormatImporter', extra='  mainObjectFileID: 11400000\n'):
    w(path + '.meta', 'fileFormatVersion: 2\nguid: %s\n%s:\n  externalObjects: {}\n%s  userData: \n  assetBundleName: \n  assetBundleVariant: \n' % (g, importer, extra))

def material(name):
    r, g, b, gl = COLORS[name]
    path = '%s/Furniture%s.mat' % (MATS, name)
    w(path, '''%%YAML 1.1
%%TAG !u! tag:unity3d.com,2011:
--- !u!21 &2100000
Material:
  serializedVersion: 8
  m_ObjectHideFlags: 0
  m_CorrespondingSourceObject: {fileID: 0}
  m_PrefabInstance: {fileID: 0}
  m_PrefabAsset: {fileID: 0}
  m_Name: Furniture%s
  m_Shader: {fileID: 46, guid: 0000000000000000f000000000000000, type: 0}
  m_Parent: {fileID: 0}
  m_ModifiedSerializedProperties: 0
  m_ValidKeywords: []
  m_InvalidKeywords: []
  m_LightmapFlags: 4
  m_EnableInstancingVariants: 0
  m_DoubleSidedGI: 0
  m_CustomRenderQueue: -1
  stringTagMap: {}
  disabledShaderPasses: []
  m_LockedProperties: 
  m_SavedProperties:
    serializedVersion: 3
    m_TexEnvs: []
    m_Ints: []
    m_Floats:
    - _Glossiness: %s
    - _Metallic: 0
    m_Colors:
    - _Color: {r: %s, g: %s, b: %s, a: 1}
  m_BuildTextureStacks: []
''' % (name, gl, r, g, b))
    meta(path, guid('mat/' + name), extra='  mainObjectFileID: 2100000\n')
    return guid('mat/' + name)

def prefab(pid, parts):
    k = lambda s: fid(pid + '/' + s)
    root, body = k('root'), k('body')
    comps = [k('tf'), k('item'), k('rb'), k('bodyc'), k('light'), k('safe'), k('rec'), k('play')]
    out = ['%YAML 1.1\n%TAG !u! tag:unity3d.com,2011:\n']
    def go(i, name, comp, extra=''):
        return '--- !u!1 &%d\nGameObject:\n  m_ObjectHideFlags: 0\n  m_CorrespondingSourceObject: {fileID: 0}\n  m_PrefabInstance: {fileID: 0}\n  m_PrefabAsset: {fileID: 0}\n  serializedVersion: 6\n  m_Component:\n%s  m_Layer: 0\n  m_Name: %s\n  m_TagString: Untagged\n  m_Icon: {fileID: 0}\n  m_NavMeshLayer: 0\n  m_StaticEditorFlags: 0\n  m_IsActive: 1\n' % (i, ''.join('  - component: {fileID: %d}\n' % c for c in comp), name)
    def tf(i, goid, pos, scale, children, father):
        return ('--- !u!4 &%d\nTransform:\n  m_ObjectHideFlags: 0\n  m_CorrespondingSourceObject: {fileID: 0}\n  m_PrefabInstance: {fileID: 0}\n  m_PrefabAsset: {fileID: 0}\n  m_GameObject: {fileID: %d}\n  serializedVersion: 2\n  m_LocalRotation: {x: 0, y: 0, z: 0, w: 1}\n  m_LocalPosition: {x: %.4f, y: %.4f, z: %.4f}\n  m_LocalScale: {x: %.4f, y: %.4f, z: %.4f}\n  m_ConstrainProportionsScale: 0\n  m_Children:\n%s  m_Father: {fileID: %d}\n  m_LocalEulerAnglesHint: {x: 0, y: 0, z: 0}\n'
                % (i, goid, pos[0], pos[1], pos[2], scale[0], scale[1], scale[2], ''.join('  - {fileID: %d}\n' % c for c in children) or '  []\n', father)).replace('m_Children:\n  []\n', 'm_Children: []\n')
    def mb(i, goid, script, fields):
        return '--- !u!114 &%d\nMonoBehaviour:\n  m_ObjectHideFlags: 0\n  m_CorrespondingSourceObject: {fileID: 0}\n  m_PrefabInstance: {fileID: 0}\n  m_PrefabAsset: {fileID: 0}\n  m_GameObject: {fileID: %d}\n  m_Enabled: 1\n  m_EditorHideFlags: 0\n  m_Script: {fileID: 11500000, guid: %s, type: 3}\n  m_Name: \n  m_EditorClassIdentifier: \n%s' % (i, goid, script, fields)
    n = len(parts)
    pg = [(k('p%d' % j), k('p%d_tf' % j), k('p%d_mf' % j), k('p%d_mr' % j), k('p%d_bc' % j)) for j in range(n)]
    out.append(go(root, pid, comps))
    out.append(tf(comps[0], root, (0, 0, 0), (1, 1, 1), [k('body_tf')], 0))
    out.append(mb(comps[1], root, S['item'], '  id: %s\n' % pid))
    out.append('--- !u!54 &%d\nRigidbody:\n  m_ObjectHideFlags: 0\n  m_CorrespondingSourceObject: {fileID: 0}\n  m_PrefabInstance: {fileID: 0}\n  m_PrefabAsset: {fileID: 0}\n  m_GameObject: {fileID: %d}\n  serializedVersion: 4\n  m_Mass: 0.5\n  m_Drag: 0\n  m_AngularDrag: 0.05\n  m_CenterOfMass: {x: 0, y: 0, z: 0}\n  m_InertiaTensor: {x: 1, y: 1, z: 1}\n  m_InertiaRotation: {x: 0, y: 0, z: 0, w: 1}\n  m_IncludeLayers:\n    serializedVersion: 2\n    m_Bits: 0\n  m_ExcludeLayers:\n    serializedVersion: 2\n    m_Bits: 0\n  m_ImplicitCom: 1\n  m_ImplicitTensor: 1\n  m_UseGravity: 0\n  m_IsKinematic: 0\n  m_Interpolate: 0\n  m_Constraints: 0\n  m_CollisionDetection: 0\n' % (comps[2], root))
    out.append(mb(comps[3], root, S['body'], '  bodColliders:\n%s  bodyObject: {fileID: %d}\n  width: 1\n  height: 1\n' % (''.join('  - {fileID: %d}\n' % g[4] for g in pg), k('body_tf'))))
    out.append(mb(comps[4], root, S['light'], '  meshRenderer: {fileID: %d}\n  primaryMat: {fileID: 2100000, guid: %s, type: 2}\n  positiveHighlightMat: {fileID: 2100000, guid: %s, type: 2}\n  negativeHighlightMat: {fileID: 2100000, guid: %s, type: 2}\n' % (pg[0][3], guid('mat/' + parts[0][6]), S['pos'], S['neg'])))
    out.append(mb(comps[5], root, S['safe'], '  yBuff: 0.001\n'))
    out.append(mb(comps[6], root, S['rec'], ''))
    out.append(mb(comps[7], root, S['play'], ''))
    out.append(go(body, 'Body', [k('body_tf')]))
    out.append(tf(k('body_tf'), body, (0, 0, 0), (1, 1, 1), [g[1] for g in pg], comps[0]))
    for j, (x0, y0, z0, x1, y1, z1, m) in enumerate(parts):
        g = pg[j]
        out.append(go(g[0], 'Part%d' % j, [g[1], g[2], g[3], g[4]]))
        out.append(tf(g[1], g[0], ((x0 + x1) / 2, (y0 + y1) / 2, (z0 + z1) / 2), (x1 - x0, y1 - y0, z1 - z0), [], k('body_tf')))
        out.append('--- !u!33 &%d\nMeshFilter:\n  m_ObjectHideFlags: 0\n  m_CorrespondingSourceObject: {fileID: 0}\n  m_PrefabInstance: {fileID: 0}\n  m_PrefabAsset: {fileID: 0}\n  m_GameObject: {fileID: %d}\n  m_Mesh: {fileID: 10202, guid: 0000000000000000e000000000000000, type: 0}\n' % (g[2], g[0]))
        out.append('--- !u!23 &%d\nMeshRenderer:\n  m_ObjectHideFlags: 0\n  m_CorrespondingSourceObject: {fileID: 0}\n  m_PrefabInstance: {fileID: 0}\n  m_PrefabAsset: {fileID: 0}\n  m_GameObject: {fileID: %d}\n  m_Enabled: 1\n  m_CastShadows: 1\n  m_ReceiveShadows: 1\n  m_DynamicOccludee: 1\n  m_StaticShadowCaster: 0\n  m_MotionVectors: 1\n  m_LightProbeUsage: 1\n  m_ReflectionProbeUsage: 1\n  m_RayTracingMode: 2\n  m_RayTraceProcedural: 0\n  m_RenderingLayerMask: 1\n  m_RendererPriority: 0\n  m_Materials:\n  - {fileID: 2100000, guid: %s, type: 2}\n  m_StaticBatchInfo:\n    firstSubMesh: 0\n    subMeshCount: 0\n  m_StaticBatchRoot: {fileID: 0}\n  m_ProbeAnchor: {fileID: 0}\n  m_LightProbeVolumeOverride: {fileID: 0}\n  m_ScaleInLightmap: 1\n  m_ReceiveGI: 1\n  m_PreserveUVs: 0\n  m_IgnoreNormalsForChartDetection: 0\n  m_ImportantGI: 0\n  m_StitchLightmapSeams: 1\n  m_SelectedEditorRenderState: 3\n  m_MinimumChartSize: 4\n  m_AutoUVMaxDistance: 0.5\n  m_AutoUVMaxAngle: 89\n  m_LightmapParameters: {fileID: 0}\n  m_SortingLayerID: 0\n  m_SortingLayer: 0\n  m_SortingOrder: 0\n' % (g[3], g[0], guid('mat/' + m)))
        out.append('--- !u!65 &%d\nBoxCollider:\n  m_ObjectHideFlags: 0\n  m_CorrespondingSourceObject: {fileID: 0}\n  m_PrefabInstance: {fileID: 0}\n  m_PrefabAsset: {fileID: 0}\n  m_GameObject: {fileID: %d}\n  m_Material: {fileID: 0}\n  m_IncludeLayers:\n    serializedVersion: 2\n    m_Bits: 0\n  m_ExcludeLayers:\n    serializedVersion: 2\n    m_Bits: 0\n  m_LayerOverridePriority: 0\n  m_IsTrigger: 0\n  m_ProvidesContacts: 0\n  m_Enabled: 1\n  serializedVersion: 3\n  m_Size: {x: 1, y: 1, z: 1}\n  m_Center: {x: 0, y: 0, z: 0}\n' % (g[4], g[0]))
    w('%s/%s.prefab' % (PREFABS, pid), ''.join(out))
    meta('%s/%s.prefab' % (PREFABS, pid), guid('prefab/' + pid), 'PrefabImporter', '')
    return root

# ---- icon: simple isometric render of the boxes ----
def icon(pid, name, parts):
    N = 256
    big = 3
    im = Image.new('RGBA', (N * big, N * big), (0, 0, 0, 0))
    d = ImageDraw.Draw(im)
    c, s = math.cos(math.radians(40)), math.sin(math.radians(40))
    def proj(x, y, z):
        X, Z = x * c - z * s, x * s + z * c   # turn the piece, then look from the front-above
        return (X, -(y * 0.9) + Z * 0.5)
    allp = [proj(x, y, z) for b in parts for x in (b[0], b[3]) for y in (b[1], b[4]) for z in (b[2], b[5])]
    minx, maxx = min(p[0] for p in allp), max(p[0] for p in allp)
    miny, maxy = min(p[1] for p in allp), max(p[1] for p in allp)
    sc = N * big * 0.78 / max(maxx - minx, maxy - miny)
    ox = N * big / 2 - (minx + maxx) / 2 * sc
    oy = N * big / 2 - (miny + maxy) / 2 * sc
    P = lambda x, y, z: tuple(v * sc + o for v, o in zip(proj(x, y, z), (ox, oy)))
    # painter's order: far to near, low to high
    order = sorted(parts, key=lambda b: ((b[0] + b[3]) / 2 * s + (b[2] + b[5]) / 2 * c, (b[1] + b[4]) / 2))
    for x0, y0, z0, x1, y1, z1, m in order:
        r, g, b, _ = COLORS[m]
        shade = lambda f: tuple(int(min(255, v * 255 * f)) for v in (r, g, b)) + (255,)
        d.polygon([P(x0, y1, z0), P(x1, y1, z0), P(x1, y1, z1), P(x0, y1, z1)], fill=shade(1.15))  # top
        d.polygon([P(x0, y0, z1), P(x1, y0, z1), P(x1, y1, z1), P(x0, y1, z1)], fill=shade(0.85))  # front (+z)
        d.polygon([P(x1, y0, z0), P(x1, y0, z1), P(x1, y1, z1), P(x1, y1, z0)], fill=shade(0.65))  # right (+x)
    im = im.resize((N, N), Image.LANCZOS)
    path = '%s/%s.png' % (ICONS, name)
    full = os.path.join(ROOT, path)
    im.save(full)
    src = open(os.path.join(ROOT, ICONS, 'Student Chair.png.meta')).read()
    g = guid('icon/' + pid)
    src = re.sub(r'guid: [0-9a-f]{32}', 'guid: ' + g, src, count=1)
    src = re.sub(r'spriteID: [0-9a-f]{32}', 'spriteID: ' + hashlib.md5(('sprite' + pid).encode()).hexdigest(), src)
    open(full + '.meta', 'w', newline='\n').write(src)
    return g

def asset(path, name, script, fields, g):
    w(path, '%%YAML 1.1\n%%TAG !u! tag:unity3d.com,2011:\n--- !u!114 &11400000\nMonoBehaviour:\n  m_ObjectHideFlags: 0\n  m_CorrespondingSourceObject: {fileID: 0}\n  m_PrefabInstance: {fileID: 0}\n  m_PrefabAsset: {fileID: 0}\n  m_GameObject: {fileID: 0}\n  m_Enabled: 1\n  m_EditorHideFlags: 0\n  m_Script: {fileID: 11500000, guid: %s, type: 3}\n  m_Name: %s\n  m_EditorClassIdentifier: \n%s' % (script, name, fields))
    meta(path, g)

def main():
    for name in COLORS:
        material(name)
    new_fact = []
    for pid, name, cat, parts in ITEM_DEFS:
        root = prefab(pid, parts)
        ig = icon(pid, name, parts)
        fg = guid('factory/' + pid)
        asset('%s/%sFactory.asset' % (FACT, pid), pid + 'Factory', S['factory'],
              '  factoryItem: {fileID: %d, guid: %s, type: 3}\n' % (root, guid('prefab/' + pid)), fg)
        new_fact.append(fg)
        asset('%s/%s.asset' % (ITEMS, name), name, S['itemso'],
              '  Id: %s\n  Category: %s\n  Sprite: {fileID: 21300000, guid: %s, type: 3}\n' % (pid, cat, ig), guid('item/' + pid))
    for f in ('AbstractFactory_SCO.asset', 'AbstractFactory_SCO2.asset'):
        p = os.path.join(ROOT, FACT, f)
        t = open(p).read()
        for fg in new_fact:
            line = '  - {fileID: 11400000, guid: %s, type: 2}\n' % fg
            if line not in t:
                t = t.rstrip('\n') + '\n' + line
        open(p, 'w', newline='\n').write(t)
    print('generated', len(ITEM_DEFS), 'items')

if __name__ == '__main__':
    main()
