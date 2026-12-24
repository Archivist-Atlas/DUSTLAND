"""
Converts additional Western buildings (bergerie, vieille_cabane, grange_2, cabane_animaux)
and cheval_2 via watertight QEM, plus creates AppIcon_TransparentFg.png for full-bleed Android Adaptive Icons.
"""
import os
import sys
from PIL import Image

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
sys.path.insert(0, os.path.join(ROOT, "Tools"))
from qem_convert_assets import convert_glb_qem

ART = os.path.join(ROOT, "Assets", "_Project", "Art")


def create_transparent_fg():
    out = os.path.join(ART, "UI", "AppIcon_TransparentFg.png")
    os.makedirs(os.path.dirname(out), exist_ok=True)
    Image.new("RGBA", (64, 64), (0, 0, 0, 0)).save(out)
    print("Saved AppIcon_TransparentFg.png")


def convert_more_assets():
    jobs = [
        (os.path.join(ROOT, "datas", "animaux", "chevaux", "cheval_2.glb"), os.path.join(ART, "Characters", "Animals", "Cheval2"), "Cheval2", 18000, 1024),
        (os.path.join(ROOT, "datas", "batiments", "bergerie.glb"), os.path.join(ART, "Props", "Buildings", "Bergerie"), "Bergerie", 24000, 1024),
        (os.path.join(ROOT, "datas", "batiments", "vielle_cabane_abimé.glb"), os.path.join(ART, "Props", "Buildings", "VieilleCabane"), "VieilleCabane", 22000, 1024),
        (os.path.join(ROOT, "datas", "batiments", "grange_2.glb"), os.path.join(ART, "Props", "Buildings", "Grange2"), "Grange2", 24000, 1024),
        (os.path.join(ROOT, "datas", "batiments", "cabane_aniamaux.glb"), os.path.join(ART, "Props", "Buildings", "CabaneAnimaux"), "CabaneAnimaux", 20000, 1024),
    ]
    for glb_path, out_dir, name, tris, tex_sz in jobs:
        if os.path.isfile(glb_path):
            convert_glb_qem(glb_path, out_dir, name, target_tris=tris, max_tex_size=tex_sz)
        else:
            print("MISSING:", glb_path)


if __name__ == "__main__":
    create_transparent_fg()
    convert_more_assets()
    print("Extra buildings, Cheval2, and Adaptive Icon layer ready!")
