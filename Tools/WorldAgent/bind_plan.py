"""PC development only: bind a reviewed operation file to the current F6 request."""
import json
import sys
from pathlib import Path

folder = Path(__file__).resolve().parents[2] / "WorldExchange"
request = json.loads((folder / "request.json").read_text(encoding="utf-8-sig"))
ops = Path(sys.argv[1]).read_text(encoding="utf-8-sig").strip()
plan = f'world {request["requestId"]} {request["revision"]}\n{ops}\ncommit\n'
(folder / "response.txt").write_text(plan, encoding="utf-8")
print("Prepared offline geometry for F9. No inference performed.")
