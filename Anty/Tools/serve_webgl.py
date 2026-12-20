"""Serve the local Unity WebGL build, including precompressed artifacts."""
from functools import partial
from http.server import SimpleHTTPRequestHandler, ThreadingHTTPServer
from pathlib import Path
from urllib.parse import urlsplit


class UnityHandler(SimpleHTTPRequestHandler):
    def guess_type(self, path):
        if path.endswith((".br", ".gz")):
            path = path.rsplit(".", 1)[0]
        return {".wasm": "application/wasm", ".js": "application/javascript",
                ".data": "application/octet-stream"}.get(Path(path).suffix, super().guess_type(path))

    def end_headers(self):
        suffix = Path(urlsplit(self.path).path).suffix
        encoding = {".br": "br", ".gz": "gzip"}.get(suffix)
        if encoding and Path(self.translate_path(self.path)).is_file():
            self.send_header("Content-Encoding", encoding)
        self.send_header("Cache-Control", "no-store")
        super().end_headers()


if __name__ == "__main__":
    root = Path(__file__).resolve().parents[1] / "Builds" / "WebGL"
    if not (root / "index.html").is_file():
        raise SystemExit("Build WebGL into Builds/WebGL first.")
    with ThreadingHTTPServer(("127.0.0.1", 8765), partial(UnityHandler, directory=str(root))) as server:
        print("Anty: http://127.0.0.1:8765/", flush=True)
        server.serve_forever()
