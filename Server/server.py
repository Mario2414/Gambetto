"""Gambetto community level server.

A small HTTP + JSON API that stores the levels players publish from the in-game level maker.
Standard library only (http.server + sqlite3), so it runs anywhere Python 3.9+ is installed.

    python server.py                      # http://localhost:8787, database next to this file
    python server.py --host 0.0.0.0 --port 8080 --db /var/lib/gambetto/levels.db

Endpoints
    GET  /api/health                      -> {"ok": true}
    GET  /api/levels?sort=new|top|played&q=text&limit=50
    GET  /api/levels/<code>               -> one level, with its rows
    POST /api/levels                      -> publish {name, author, rows, tested}; returns {code}

A level's "rows" are the grid from top to bottom, one string per row with the cells separated by
commas, exactly like a line of the game's level CSV files (without the outer ring of pits).
    POST /api/levels/<code>/play          -> count a play
    POST /api/levels/<code>/complete      -> count a win
    POST /api/levels/<code>/like          -> add a like
"""

import argparse
import json
import os
import re
import secrets
import sqlite3
import threading
import time
from http import HTTPStatus
from http.server import BaseHTTPRequestHandler, ThreadingHTTPServer
from urllib.parse import parse_qs, urlparse

# Same symbols the game reads (see Docs/guideCSV.md). Enemies may carry a behaviour id (1 = hunts
# you from the start, 2 = sleeps until you come close).
ALLOWED_TOKEN = re.compile(r"^(|X|S|E|(P|R|B|KN|Q)[12]?|PK|PB|PR|PP|UNLOCK|DOOR|BOMB)$")
MIN_SIZE, MAX_SIZE = 4, 16
MAX_NAME, MAX_AUTHOR = 40, 24
CODE_ALPHABET = "ABCDEFGHJKLMNPQRSTUVWXYZ23456789"  # no 0/O or 1/I, so codes are easy to read out
CODE_LENGTH = 6
MAX_BODY = 64 * 1024
PUBLISH_LIMIT_PER_MINUTE = 6


class ValidationError(Exception):
    pass


def clean_text(value, max_length, field):
    if not isinstance(value, str):
        raise ValidationError(f"{field} must be text")
    value = " ".join(value.split())  # collapse whitespace and drop control characters
    value = "".join(ch for ch in value if ch.isprintable())
    if not value:
        raise ValidationError(f"{field} can't be empty")
    if len(value) > max_length:
        raise ValidationError(f"{field} can be at most {max_length} characters")
    return value


def validate_rows(grid):
    """grid: list of row strings (top to bottom), cells separated by commas."""
    if not isinstance(grid, list) or not grid:
        raise ValidationError("rows must be a list of rows")
    if not all(isinstance(row, str) for row in grid):
        raise ValidationError("each row must be text")
    grid = [row.split(",") for row in grid]
    height = len(grid)
    if not MIN_SIZE <= height <= MAX_SIZE:
        raise ValidationError(f"grid height must be between {MIN_SIZE} and {MAX_SIZE}")
    width = None
    counts = {"S": 0, "E": 0, "UNLOCK": 0, "DOOR": 0}
    rows = []
    for row in grid:
        if width is None:
            width = len(row)
            if not MIN_SIZE <= width <= MAX_SIZE:
                raise ValidationError(f"grid width must be between {MIN_SIZE} and {MAX_SIZE}")
        elif len(row) != width:
            raise ValidationError("all grid rows must have the same length")
        clean = []
        for cell in row:
            if not isinstance(cell, str):
                raise ValidationError("grid cells must be text")
            token = cell.strip().upper()
            if not ALLOWED_TOKEN.match(token):
                raise ValidationError(f"unknown cell value '{cell[:10]}'")
            if token in counts:
                counts[token] += 1
            clean.append(token)
        rows.append(",".join(clean))
    if counts["S"] != 1:
        raise ValidationError("the level needs exactly one start square")
    if counts["E"] != 1:
        raise ValidationError("the level needs exactly one exit")
    if counts["UNLOCK"] > 1:
        raise ValidationError("a level can have at most one key")
    if counts["DOOR"] and not counts["UNLOCK"]:
        raise ValidationError("doors need a key to open them")
    return rows


class Store:
    def __init__(self, path):
        self.path = path
        self.lock = threading.Lock()
        self.db = sqlite3.connect(path, check_same_thread=False)
        self.db.row_factory = sqlite3.Row
        self.db.executescript(
            """
            CREATE TABLE IF NOT EXISTS levels (
                code TEXT PRIMARY KEY,
                name TEXT NOT NULL,
                author TEXT NOT NULL,
                rows TEXT NOT NULL,
                width INTEGER NOT NULL,
                height INTEGER NOT NULL,
                created REAL NOT NULL,
                plays INTEGER NOT NULL DEFAULT 0,
                wins INTEGER NOT NULL DEFAULT 0,
                likes INTEGER NOT NULL DEFAULT 0,
                hidden INTEGER NOT NULL DEFAULT 0
            );
            CREATE INDEX IF NOT EXISTS levels_created ON levels(created);
            """
        )
        self.db.commit()

    def new_code(self):
        while True:
            code = "".join(secrets.choice(CODE_ALPHABET) for _ in range(CODE_LENGTH))
            if not self.db.execute("SELECT 1 FROM levels WHERE code=?", (code,)).fetchone():
                return code

    def publish(self, name, author, rows):
        with self.lock:
            code = self.new_code()
            self.db.execute(
                "INSERT INTO levels(code,name,author,rows,width,height,created) VALUES(?,?,?,?,?,?,?)",
                (code, name, author, json.dumps(rows), len(rows[0].split(",")), len(rows), time.time()),
            )
            self.db.commit()
            return code

    def list(self, sort, query, limit):
        order = {
            "new": "created DESC",
            "top": "likes DESC, wins DESC, created DESC",
            "played": "plays DESC, created DESC",
        }.get(sort, "created DESC")
        sql = "SELECT code,name,author,width,height,created,plays,wins,likes FROM levels WHERE hidden=0"
        args = []
        if query:
            sql += " AND (name LIKE ? OR author LIKE ? OR code = ?)"
            like = "%" + query.replace("%", "").replace("_", "") + "%"
            args += [like, like, query.upper()]
        sql += f" ORDER BY {order} LIMIT ?"
        args.append(limit)
        with self.lock:
            return [dict(r) for r in self.db.execute(sql, args).fetchall()]

    def get(self, code):
        with self.lock:
            row = self.db.execute("SELECT * FROM levels WHERE code=? AND hidden=0", (code,)).fetchone()
        if not row:
            return None
        level = dict(row)
        level["rows"] = json.loads(level["rows"])
        del level["hidden"]
        return level

    def bump(self, code, column):
        assert column in ("plays", "wins", "likes")
        with self.lock:
            cur = self.db.execute(
                f"UPDATE levels SET {column}={column}+1 WHERE code=? AND hidden=0", (code,)
            )
            self.db.commit()
            return cur.rowcount > 0


class RateLimiter:
    def __init__(self, per_minute):
        self.per_minute = per_minute
        self.hits = {}
        self.lock = threading.Lock()

    def allow(self, key):
        now = time.time()
        with self.lock:
            recent = [t for t in self.hits.get(key, []) if now - t < 60]
            if len(recent) >= self.per_minute:
                self.hits[key] = recent
                return False
            recent.append(now)
            self.hits[key] = recent
            return True


def make_handler(store, limiter):
    level_path = re.compile(r"^/api/levels/([A-Za-z0-9]{%d})(?:/(play|complete|like))?$" % CODE_LENGTH)

    class Handler(BaseHTTPRequestHandler):
        server_version = "GambettoLevels/1.0"

        def send_json(self, status, payload):
            body = json.dumps(payload).encode("utf-8")
            self.send_response(status)
            self.send_header("Content-Type", "application/json; charset=utf-8")
            self.send_header("Content-Length", str(len(body)))
            self.send_header("Access-Control-Allow-Origin", "*")
            self.end_headers()
            self.wfile.write(body)

        def error(self, status, message):
            self.send_json(status, {"error": message})

        def do_OPTIONS(self):
            self.send_response(HTTPStatus.NO_CONTENT)
            self.send_header("Access-Control-Allow-Origin", "*")
            self.send_header("Access-Control-Allow-Methods", "GET, POST, OPTIONS")
            self.send_header("Access-Control-Allow-Headers", "Content-Type")
            self.end_headers()

        def do_GET(self):
            url = urlparse(self.path)
            if url.path == "/api/health":
                return self.send_json(HTTPStatus.OK, {"ok": True})
            if url.path == "/api/levels":
                params = parse_qs(url.query)
                sort = params.get("sort", ["new"])[0]
                query = params.get("q", [""])[0].strip()[:40]
                try:
                    limit = max(1, min(100, int(params.get("limit", ["50"])[0])))
                except ValueError:
                    limit = 50
                return self.send_json(HTTPStatus.OK, {"levels": store.list(sort, query, limit)})
            match = level_path.match(url.path)
            if match and not match.group(2):
                level = store.get(match.group(1).upper())
                if not level:
                    return self.error(HTTPStatus.NOT_FOUND, "no level with that code")
                return self.send_json(HTTPStatus.OK, level)
            self.error(HTTPStatus.NOT_FOUND, "not found")

        def read_json(self):
            length = int(self.headers.get("Content-Length") or 0)
            if length > MAX_BODY:
                raise ValidationError("request too large")
            raw = self.rfile.read(length) if length else b"{}"
            try:
                return json.loads(raw.decode("utf-8"))
            except (UnicodeDecodeError, json.JSONDecodeError):
                raise ValidationError("body must be JSON")

        def do_POST(self):
            url = urlparse(self.path)
            try:
                if url.path == "/api/levels":
                    if not limiter.allow(self.client_address[0]):
                        return self.error(HTTPStatus.TOO_MANY_REQUESTS, "too many levels published, try again in a minute")
                    body = self.read_json()
                    if not isinstance(body, dict):
                        raise ValidationError("body must be a JSON object")
                    if body.get("tested") is not True:
                        raise ValidationError("beat the level in test play before publishing it")
                    name = clean_text(body.get("name"), MAX_NAME, "name")
                    author = clean_text(body.get("author"), MAX_AUTHOR, "author")
                    rows = validate_rows(body.get("rows"))
                    code = store.publish(name, author, rows)
                    return self.send_json(HTTPStatus.CREATED, {"code": code})
                match = level_path.match(url.path)
                if match and match.group(2):
                    self.read_json()
                    column = {"play": "plays", "complete": "wins", "like": "likes"}[match.group(2)]
                    if not store.bump(match.group(1).upper(), column):
                        return self.error(HTTPStatus.NOT_FOUND, "no level with that code")
                    return self.send_json(HTTPStatus.OK, {"ok": True})
                self.error(HTTPStatus.NOT_FOUND, "not found")
            except ValidationError as e:
                self.error(HTTPStatus.BAD_REQUEST, str(e))

        def log_message(self, fmt, *args):
            print("%s %s" % (self.address_string(), fmt % args))

    return Handler


def main():
    here = os.path.dirname(os.path.abspath(__file__))
    parser = argparse.ArgumentParser(description="Gambetto community level server")
    parser.add_argument("--host", default="127.0.0.1")
    parser.add_argument("--port", type=int, default=8787)
    parser.add_argument("--db", default=os.path.join(here, "levels.db"))
    args = parser.parse_args()
    store = Store(args.db)
    server = ThreadingHTTPServer((args.host, args.port), make_handler(store, RateLimiter(PUBLISH_LIMIT_PER_MINUTE)))
    print(f"Gambetto level server on http://{args.host}:{args.port} (database: {args.db})")
    try:
        server.serve_forever()
    except KeyboardInterrupt:
        pass


if __name__ == "__main__":
    main()
