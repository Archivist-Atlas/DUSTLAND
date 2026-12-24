"""
Converts the newly added Western town buildings & iconic street props via watertight QEM
for a dense, cohesive Call-of-Juarez-style Western Main Street while staying mobile-friendly.
"""
import os
import sys

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
sys.path.insert(0, os.path.join(ROOT, "Tools"))
from qem_convert_assets import convert_glb_qem

ART = os.path.join(ROOT, "Assets", "_Project", "Art", "Props")


def main():
    jobs = [
        # Iconic Western Town Buildings
        (os.path.join(ROOT, "datas", "batiments", "bank1.glb"), os.path.join(ART, "Buildings", "Bank"), "Bank", 26000, 1024),
        (os.path.join(ROOT, "datas", "batiments", "sheriff_office.glb"), os.path.join(ART, "Buildings", "SheriffOffice"), "SheriffOffice", 24000, 1024),
        (os.path.join(ROOT, "datas", "batiments", "hotel_avec_balcon.glb"), os.path.join(ART, "Buildings", "HotelBalcon"), "HotelBalcon", 26000, 1024),
        (os.path.join(ROOT, "datas", "batiments", "train_station.glb"), os.path.join(ART, "Buildings", "TrainStation"), "TrainStation", 18000, 1024),

        # Street Dressing, Boardwalks, Windmill, Dead Trees, Lanterns & Hay
        (os.path.join(ROOT, "datas", "batiments", "trottoir_bois.glb"), os.path.join(ART, "TownProps", "TrottoirBois"), "TrottoirBois", 10000, 512),
        (os.path.join(ROOT, "datas", "batiments", "eolienne_western.glb"), os.path.join(ART, "TownProps", "Eolienne"), "Eolienne", 16000, 512),
        (os.path.join(ROOT, "datas", "batiments", "hitching-post.glb"), os.path.join(ART, "TownProps", "HitchingPost"), "HitchingPost", 8000, 512),
        (os.path.join(ROOT, "datas", "batiments", "abreuvoir.glb"), os.path.join(ART, "TownProps", "Abreuvoir"), "Abreuvoir", 8000, 512),
        (os.path.join(ROOT, "datas", "batiments", "arbre_mort.glb"), os.path.join(ART, "TownProps", "ArbreMort1"), "ArbreMort1", 12000, 512),
        (os.path.join(ROOT, "datas", "batiments", "arbre_mort_2.glb"), os.path.join(ART, "TownProps", "ArbreMort2"), "ArbreMort2", 12000, 512),
        (os.path.join(ROOT, "datas", "objets", "lanterne.glb"), os.path.join(ART, "TownProps", "Lanterne"), "Lanterne", 6000, 512),
        (os.path.join(ROOT, "datas", "paysage", "foin_5.glb"), os.path.join(ART, "TownProps", "Foin"), "Foin", 10000, 512),
    ]
    for glb_path, out_dir, name, tris, tex_sz in jobs:
        if os.path.isfile(glb_path):
            convert_glb_qem(glb_path, out_dir, name, target_tris=tris, max_tex_size=tex_sz)
        else:
            print("MISSING:", glb_path)


if __name__ == "__main__":
    main()
