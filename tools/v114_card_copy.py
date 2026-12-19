"""Visible sample fields for the V1.1.4 font and line-break inputs."""
FACE_FIELDS = ("faceValue", "faceText")
CARD_CATALOG = "Resources/Data/CardText114.json"


def sample_texts(catalog):
    def value(card, key, text):
        if not isinstance(text, str) or not text:
            raise ValueError(f"{card['id']}.{key} must be nonempty player text")
        return text

    def fields(card, entry, prefix=""):
        for key in (*FACE_FIELDS, "effect"):
            yield value(card, prefix + key, entry[key])
        for key in ("tips", "more"):
            parts = entry[key]
            if not isinstance(parts, list):
                raise ValueError(f"{card['id']}.{prefix}{key} must contain a list of player text")
            for part in parts:
                yield value(card, prefix + key, part)

    for card in catalog["cards"]:
        yield from fields(card, card)
    # p1.1.6 (W2T, W8a): the diamond side of a card is drawn with the same faces, hovers and details, so its texts are
    # font and line-break inputs too. They follow every one-star text, so the one-star order above is unchanged.
    for card in catalog["cards"]:
        if "diamond" in card:
            yield from fields(card, card["diamond"], "diamond.")
    cover = catalog["menuOnly"]
    for key in FACE_FIELDS:
        yield value(cover, key, cover[key])


def configured_faces(config):
    """The full-release generator places the approved face fields on controllers."""
    for card in config.get("controllers", []):
        for field in FACE_FIELDS:
            if field in card:
                text = card[field]
                if not isinstance(text, str) or not text:
                    raise ValueError(f"{card['id']}.{field} must be nonempty player text")
                yield text
