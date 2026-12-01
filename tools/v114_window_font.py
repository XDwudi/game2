"""Preserve the pre-run dynamic TMP atlas across independent Unity editor launches."""
from hashlib import sha256
import json
import os
from pathlib import Path
import re
from tempfile import NamedTemporaryFile


FONT = Path("DicePrototype/Assets/Game/Fonts/DiceChineseFallback.asset")
ATLAS_FIELDS = {
    b"114": {b"m_CharacterTable", b"m_FontFeatureTable", b"m_FreeGlyphRects",
             b"m_GlyphTable", b"m_UsedGlyphRects"},
    b"28": {b"_typelessdata"},
}


def non_atlas_data(data):
    """Keep object headers, material, font settings and all fields except generated cache values."""
    kind, skip = None, False
    kept = []
    for line in data.splitlines(keepends=True):
        header = re.match(rb"^--- !u!(\d+) ", line)
        field = re.match(rb"^  ([^\s:-][^:]*):", line)
        if header:
            kind, skip = header[1], False
        elif field:
            skip = field[1] in ATLAS_FIELDS.get(kind, ())
            if skip:
                kept.append(field[1])
        if not skip:
            kept.append(line)
    return b"".join(kept)


def preserve_window_font(root, initial, evidence, folder):
    """Call after the windowed editor exits. Never replace intervening project or material edits."""
    asset = root / FONT
    current = asset.read_bytes()
    prior_hash = sha256(initial).hexdigest()
    current_hash = sha256(current).hexdigest()
    receipt = {"before": prior_hash, "editorExit": current_hash, "restored": False}
    if current == initial:
        return receipt
    if not evidence or not evidence.get("binding") or not evidence.get("xml"):
        raise ValueError("Changed dynamic font has no bound NUnit report. Its file has been preserved.")
    binding_path, report_path = (root / evidence[key] for key in ("binding", "xml"))
    binding = json.loads(binding_path.read_text("utf-8-sig"))
    report = binding["report"]
    if (root / report["path"]).resolve() != report_path.resolve() or sha256(report_path.read_bytes()).hexdigest() != report["sha256"]:
        raise ValueError("NUnit report does not match the window's binding")
    for phase in ("started", "finished"):
        entries = [f["sha256"] for f in binding[phase]["files"] if f["path"] == FONT.as_posix()]
        if entries != [prior_hash]:
            raise ValueError(f"Fallback font changed before the {phase} snapshot")
    if asset.stat().st_mtime_ns < max(report_path.stat().st_mtime_ns, binding_path.stat().st_mtime_ns):
        raise ValueError("Fallback font write predates the final evidence")
    if b"  m_AtlasPopulationMode: 1" not in initial or non_atlas_data(initial) != non_atlas_data(current):
        raise ValueError("Fallback font contains a change outside its dynamic glyph cache")
    backup = folder / ("editor-exit-font-" + current_hash + ".asset")
    if backup.is_file() and sha256(backup.read_bytes()).hexdigest() != current_hash:
        raise ValueError("Existing editor-exit font backup has a different digest")
    if not backup.exists():
        backup.write_bytes(current)
    with NamedTemporaryFile(dir=asset.parent, delete=False) as temp:
        temp.write(initial)
        temp_path = Path(temp.name)
    try:
        if asset.read_bytes() != current:
            raise ValueError("Fallback font changed during restoration")
        os.replace(temp_path, asset)
    finally:
        temp_path.unlink(missing_ok=True)
    receipt.update(restored=True, backup=backup.as_posix())
    return receipt
