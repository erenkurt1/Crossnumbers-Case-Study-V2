import json
import re
from pathlib import Path


TOKEN_RE = re.compile(r"\{([A-Za-z0-9_]+)\}")


def eval_expr(expr: str, values: dict) -> float:
    def replacer(match):
        token = match.group(1)
        if token not in values:
            raise KeyError(f"Missing token {token}")
        return str(values[token])

    filled = TOKEN_RE.sub(replacer, expr)
    left, right = filled.split("=")
    # Controlled input from repository; eval used here for fast offline verification.
    left_val = eval(left, {"__builtins__": {}}, {})
    right_val = eval(right, {"__builtins__": {}}, {})
    return float(left_val) - float(right_val)


def main() -> None:
    root = Path(__file__).resolve().parents[1]
    levels = json.loads((root / "Assets/Resources/Levels/levels.json").read_text(encoding="utf-8"))
    solutions = json.loads((root / "Assets/Resources/Levels/solutions.json").read_text(encoding="utf-8"))["solutions"]

    for level in levels["levels"]:
        lid = level["levelId"]
        values = solutions[lid]
        for eq in level["equations"]:
            residual = eval_expr(eq["expression"], values)
            if abs(residual) > 1e-6:
                raise ValueError(f"Level {lid}, equation {eq['id']} invalid residual={residual}")

    print("All level equations validated successfully.")


if __name__ == "__main__":
    main()
