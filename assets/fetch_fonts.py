"""Downloads the program fonts at build time (they are not stored in the repository).

All three are under the SIL Open Font License 1.1 and come from the Google Fonts repository, pinned to one
commit and checked with SHA-256, so every build gets exactly these bytes:
  Black Ops One  - titles (stencil)
  Saira          - body text (variable font; fixed Regular and SemiBold copies are made from it, because WPF
                   shows only the thinnest style of a variable font)
  Press Start 2P - the Sergeant's speech bubble (pixel font)
The license texts are built into the program next to the fonts.
"""
import hashlib
import io
import os
import urllib.request

COMMIT = "5026800714d07231937d92eb4cceabf06e05d74e"
BASE = f"https://raw.githubusercontent.com/google/fonts/{COMMIT}/ofl/"
FILES = {
    "BlackOpsOne-Regular.ttf": ("blackopsone/BlackOpsOne-Regular.ttf", "282a825b5f294377387e3969f765408157dbea8da0f5d0aae68c6bc704b145b3"),
    "BlackOpsOne-OFL.txt": ("blackopsone/OFL.txt", "f67ca4a200424868ee8fcd5464d7b35ac1cbf7723f6bfdbd19a8524689fab9a8"),
    "Saira-Variable.ttf": ("saira/Saira%5Bwdth,wght%5D.ttf", "9d050fc5a01c85f74c4257c207d50b55d1e40c37308c642f974a2c5003231dde"),
    "Saira-OFL.txt": ("saira/OFL.txt", "f2665d4718b452b3818a877191355ac884a6b9b419d35408fe7ee487e9e8f30f"),
    "PressStart2P-Regular.ttf": ("pressstart2p/PressStart2P-Regular.ttf", "034c77f1f05ec89421e4a63f0e3a4ca1ecf852cc6d2bf611f126f275728e017d"),
    "PressStart2P-OFL.txt": ("pressstart2p/OFL.txt", "705960c3281a5765ecc0b59bd4ed7ca59eed165748076bc2fc3e8fdbfeb944b0"),
}
OUT = os.path.join(os.path.dirname(os.path.abspath(__file__)), "fonts")

# Fixed styles made from the variable Saira: (file, family name, weight).
SAIRA_STYLES = [("Saira-Regular.ttf", "Saira Sgt", 420, "Regular"), ("Saira-SemiBold.ttf", "Saira Sgt SemiBold", 600, "Regular")]


def _sha256(data: bytes) -> str:
    return hashlib.sha256(data).hexdigest()


def fetch() -> None:
    os.makedirs(OUT, exist_ok=True)
    for name, (remote, expected) in FILES.items():
        path = os.path.join(OUT, name)
        if os.path.exists(path):
            with open(path, "rb") as f:
                if _sha256(f.read()) == expected:
                    continue
        with urllib.request.urlopen(BASE + remote, timeout=60) as response:
            data = response.read()
        if _sha256(data) != expected:
            raise SystemExit(f"{name}: checksum does not match. Build stopped.")
        with open(path, "wb") as f:
            f.write(data)


def make_saira_styles() -> None:
    from fontTools.ttLib import TTFont
    from fontTools.varLib import instancer

    with open(os.path.join(OUT, "Saira-Variable.ttf"), "rb") as f:
        source = f.read()
    for file_name, family, weight, style in SAIRA_STYLES:
        font = TTFont(io.BytesIO(source))
        fixed = instancer.instantiateVariableFont(font, {"wght": weight, "wdth": 100})
        # A family name of its own, so Windows never mixes it with an installed Saira.
        names = fixed["name"]
        for record in list(names.names):
            if record.nameID in (16, 17, 21, 22, 25):
                names.removeNames(nameID=record.nameID)
        names.setName(family, 1, 3, 1, 0x409)
        names.setName(style, 2, 3, 1, 0x409)
        names.setName(f"{family} {style}", 4, 3, 1, 0x409)
        names.setName(f"{family.replace(' ', '')}-{style}", 6, 3, 1, 0x409)
        fixed["OS/2"].usWeightClass = 400
        fixed.save(os.path.join(OUT, file_name))


if __name__ == "__main__":
    fetch()
    make_saira_styles()
