"""
Optimizes all DUSTLAND 3D meshes to true Android mobile polygon budgets (~18k-38k tris)
with normal-aware UV-preserving clustering (zero thin-wall black patches) and converts
datas/weapons/colt.glb into Assets/_Project/Art/Weapons/Colt1/Colt1.obj + Albedo PNG.
"""
import os
import sys

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
sys.path.insert(0, os.path.join(ROOT, "Tools"))
from import_western_glbs import convert_glb


def main():
    props = os.path.join(ROOT, "Assets", "_Project", "Art", "Props")
    chars = os.path.join(ROOT, "Assets", "_Project", "Art", "Characters")
    weapons = os.path.join(ROOT, "Assets", "_Project", "Art", "Weapons")

    jobs = [
        # First-person revolver (colt.glb) — crisp close-up detail (~18k-28k tris)
        (os.path.join(ROOT, "datas", "weapons", "colt.glb"), os.path.join(weapons, "Colt1"), "Colt1", 68, 1024, 30000),

        # Buildings — crisp mobile silhouette (~25k-45k tris instead of 100k-256k!)
        (os.path.join(ROOT, "datas", "batiments", "saloon.glb"), os.path.join(props, "Buildings", "Saloon"), "Saloon", 68, 1024, 35000),
        (os.path.join(ROOT, "datas", "batiments", "general_store.glb"), os.path.join(props, "Buildings", "GeneralStore"), "GeneralStore", 64, 1024, 30000),
        (os.path.join(ROOT, "datas", "batiments", "grange.glb"), os.path.join(props, "Buildings", "Grange"), "Grange", 64, 1024, 30000),
        (os.path.join(ROOT, "datas", "batiments", "meshy-model-2026-12-22T13-23-03-240Z.glb"), os.path.join(props, "Buildings", "WesternBuilding4"), "WesternBuilding4", 62, 1024, 30000),

        # Characters — mobile-friendly (~18k-32k tris instead of 80k-120k!)
        (os.path.join(ROOT, "datas", "personnages", "boss1.glb"), os.path.join(chars, "Boss1"), "Boss1", 56, 1024, 25000),
        (os.path.join(ROOT, "datas", "personnages", "enemy_1.glb"), os.path.join(chars, "Enemy1"), "Enemy1", 52, 1024, 22000),
        (os.path.join(ROOT, "datas", "personnages", "enemy_2.glb"), os.path.join(chars, "Enemy2"), "Enemy2", 52, 1024, 22000),
    ]

    for glb_path, out_dir, name, grid, tex_sz, thresh in jobs:
        if os.path.isfile(glb_path):
            convert_glb(glb_path, out_dir, name, target_grid_divisions=grid, max_tex_size=tex_sz, decimate_threshold=thresh)
        else:
            print("MISSING:", glb_path)


if __name__ == "__main__":
    main()
