"""Tests for the level server: python -m unittest test_server (from this folder)."""

import json
import os
import tempfile
import threading
import unittest
import urllib.error
import urllib.request
from http.server import ThreadingHTTPServer

import server

GRID = ["S,,,", ",X,Q2,", ",PK,,", ",,,E"]


class ServerTests(unittest.TestCase):
    def setUp(self):
        self.tmp = tempfile.TemporaryDirectory()
        self.store = store = server.Store(os.path.join(self.tmp.name, "levels.db"))
        self.httpd = ThreadingHTTPServer(("127.0.0.1", 0), server.make_handler(store, server.RateLimiter(100)))
        self.base = "http://127.0.0.1:%d" % self.httpd.server_address[1]
        threading.Thread(target=self.httpd.serve_forever, daemon=True).start()

    def tearDown(self):
        self.httpd.shutdown()
        self.httpd.server_close()
        self.store.db.close()
        self.tmp.cleanup()

    def call(self, method, path, body=None):
        data = json.dumps(body).encode() if body is not None else None
        req = urllib.request.Request(self.base + path, data=data, method=method, headers={"Content-Type": "application/json"})
        try:
            with urllib.request.urlopen(req) as resp:
                return resp.status, json.loads(resp.read())
        except urllib.error.HTTPError as e:
            return e.code, json.loads(e.read())

    def publish(self, **overrides):
        body = {"name": "Corridor", "author": "Mario", "rows": GRID, "tested": True}
        body.update(overrides)
        return self.call("POST", "/api/levels", body)

    def test_publish_then_fetch_and_list(self):
        status, result = self.publish()
        self.assertEqual(status, 201)
        code = result["code"]
        self.assertEqual(len(code), 6)
        status, level = self.call("GET", "/api/levels/" + code.lower())
        self.assertEqual(status, 200)
        self.assertEqual(level["rows"], GRID)
        self.assertEqual(level["name"], "Corridor")
        status, listing = self.call("GET", "/api/levels?sort=new")
        self.assertEqual([l["code"] for l in listing["levels"]], [code])
        self.assertNotIn("rows", listing["levels"][0])

    def test_counters(self):
        code = self.publish()[1]["code"]
        for action in ("play", "play", "complete", "like"):
            self.assertEqual(self.call("POST", f"/api/levels/{code}/{action}", {})[0], 200)
        level = self.call("GET", "/api/levels/" + code)[1]
        self.assertEqual((level["plays"], level["wins"], level["likes"]), (2, 1, 1))

    def test_search_and_sort(self):
        a = self.publish(name="Knight maze")[1]["code"]
        b = self.publish(name="Bishop run", author="Luca")[1]["code"]
        self.call("POST", f"/api/levels/{b}/like", {})
        self.assertEqual([l["code"] for l in self.call("GET", "/api/levels?sort=top")[1]["levels"]], [b, a])
        self.assertEqual([l["code"] for l in self.call("GET", "/api/levels?q=knight")[1]["levels"]], [a])
        self.assertEqual([l["code"] for l in self.call("GET", "/api/levels?q=luca")[1]["levels"]], [b])

    def test_rejects_bad_levels(self):
        cases = [
            dict(tested=False),
            dict(name="  "),
            dict(name="x" * 41),
            dict(rows=["S,E", ","]),  # too small
            dict(rows=GRID[:3] + [",,,"]),  # no exit
            dict(rows=["S,,,", ",,,", ",,,", ",,,E,"]),  # ragged
            dict(rows=["S,,,", ",<script>,,", ",,,", ",,,E"]),  # unknown cell
            dict(rows=["S,,,", ",DOOR,,", ",,,", ",,,E"]),  # door without a key
            dict(rows=[["S", "", "", ""]] * 4),  # not strings
        ]
        for case in cases:
            status, result = self.publish(**case)
            self.assertEqual(status, 400, case)
            self.assertIn("error", result)

    def test_unknown_code(self):
        self.assertEqual(self.call("GET", "/api/levels/ZZZZZZ")[0], 404)
        self.assertEqual(self.call("POST", "/api/levels/ZZZZZZ/like", {})[0], 404)


if __name__ == "__main__":
    unittest.main()
