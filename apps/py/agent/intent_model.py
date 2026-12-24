import json
import math
from pathlib import Path

from agent.features import featurize


class IntentModel:
    def __init__(self, labels: list[str], weights: list[list[float]], bias: list[float]):
        self.labels = labels
        self.weights = weights
        self.bias = bias

    @classmethod
    def load(cls, path: Path) -> "IntentModel":
        payload = json.loads(path.read_text(encoding="utf-8"))
        return cls(payload["labels"], payload["weights"], payload["bias"])

    def predict(self, text: str) -> tuple[str, float]:
        features = featurize(text)
        logits = []
        for row, bias in zip(self.weights, self.bias, strict=False):
            logits.append(sum(weight * value for weight, value in zip(row, features, strict=False)) + bias)
        probabilities = _softmax(logits)
        index = max(range(len(probabilities)), key=probabilities.__getitem__)
        return self.labels[index], probabilities[index]


def train(examples: list[tuple[str, str]], epochs: int = 180, learning_rate: float = 0.35) -> IntentModel:
    labels = sorted({label for _, label in examples})
    index = {label: position for position, label in enumerate(labels)}
    width = len(featurize("pix"))
    weights = [[0.0] * width for _ in labels]
    bias = [0.0 for _ in labels]
    vectors = [(featurize(text), index[label]) for text, label in examples]

    for _ in range(epochs):
        for features, target in vectors:
            logits = [
                sum(weight * value for weight, value in zip(row, features, strict=False)) + bias[row_index]
                for row_index, row in enumerate(weights)
            ]
            probabilities = _softmax(logits)
            for row_index, row in enumerate(weights):
                error = probabilities[row_index] - (1.0 if row_index == target else 0.0)
                for feature_index, value in enumerate(features):
                    row[feature_index] -= learning_rate * error * value
                bias[row_index] -= learning_rate * error

    return IntentModel(labels, weights, bias)


def _softmax(logits: list[float]) -> list[float]:
    peak = max(logits)
    shifted = [math.exp(value - peak) for value in logits]
    total = sum(shifted) or 1.0
    return [value / total for value in shifted]
