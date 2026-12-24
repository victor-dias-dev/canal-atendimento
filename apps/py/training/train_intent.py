import json
from pathlib import Path

from agent.intent_model import IntentModel, train

ROOT = Path(__file__).resolve().parents[3]


def load_examples() -> list[tuple[str, str]]:
    rows = []
    for name in ("intent_train.jsonl", "intent_extra.jsonl"):
        for line in (ROOT / "data" / name).read_text(encoding="utf-8").splitlines():
            if line.strip():
                item = json.loads(line)
                rows.append((item["text"], item["intent"]))
    return rows


def main() -> None:
    examples = load_examples()
    holdout_path = ROOT / "data" / "intent_holdout.jsonl"
    holdout = []
    if holdout_path.exists():
        holdout = [json.loads(line) for line in holdout_path.read_text(encoding="utf-8").splitlines() if line.strip()]
    model = train(examples)
    destination = ROOT / "models" / "intent.json"
    destination.parent.mkdir(exist_ok=True)
    destination.write_text(
        json.dumps({"labels": model.labels, "weights": model.weights, "bias": model.bias}, ensure_ascii=False),
        encoding="utf-8",
    )
    loaded = IntentModel.load(destination)
    correct = 0
    for item in holdout:
        predicted, _ = loaded.predict(item["text"])
        correct += int(predicted == item["intent"])
    accuracy = (correct / len(holdout)) if holdout else 1
    print(f"trained {len(examples)} examples -> {destination}")
    print(f"holdout accuracy {correct}/{len(holdout)} = {accuracy:.0%}")


if __name__ == "__main__":
    main()
