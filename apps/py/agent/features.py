import hashlib
import math
import re

DIM = 256


def featurize(text: str) -> list[float]:
    tokens = re.findall(r"\w+", text.lower(), flags=re.UNICODE)
    grams = tokens + [f"{a}_{b}" for a, b in zip(tokens, tokens[1:], strict=False)]
    vector = [0.0] * DIM
    for gram in grams:
        digest = hashlib.md5(gram.encode("utf-8")).hexdigest()
        vector[int(digest, 16) % DIM] += 1.0
    norm = math.sqrt(sum(value * value for value in vector)) or 1.0
    return [value / norm for value in vector]


def cosine(left: list[float], right: list[float]) -> float:
    return sum(a * b for a, b in zip(left, right, strict=False))


def parse_amount_cents(text: str) -> int | None:
    brl = re.search(r"r\$\s*(\d{1,3}(?:\.\d{3})*),(\d{2})", text, flags=re.IGNORECASE)
    if brl:
        whole = brl.group(1).replace(".", "")
        return int(whole) * 100 + int(brl.group(2))
    reais = re.search(r"(\d+(?:[.,]\d+)?)\s*reais", text, flags=re.IGNORECASE)
    if reais:
        return _loose_number(reais.group(1))
    plain = re.search(r"\b(\d{1,7})(?:[.,](\d{2}))?\b", text)
    if plain:
        cents = int(plain.group(2) or "0")
        return int(plain.group(1)) * 100 + cents
    return None


def _loose_number(raw: str) -> int:
    if "," in raw:
        whole, frac = raw.split(",", 1)
        return int(whole.replace(".", "")) * 100 + int(frac[:2].ljust(2, "0"))
    if "." in raw and len(raw.split(".")[-1]) == 2:
        whole, frac = raw.rsplit(".", 1)
        return int(whole.replace(".", "")) * 100 + int(frac)
    return int(raw.replace(".", "")) * 100


def parse_pix_key(text: str) -> str | None:
    email = re.search(r"[\w.+-]+@[\w.-]+\.\w+", text)
    if email:
        return email.group(0)
    phone = re.search(r"\b(?:\+?55)?\d{10,11}\b", text)
    if phone:
        return phone.group(0)
    return None


def parse_last4(text: str) -> str | None:
    match = re.search(r"(?:final|cart[aã]o)\D{0,12}(\d{4})", text, flags=re.IGNORECASE)
    return match.group(1) if match else None
