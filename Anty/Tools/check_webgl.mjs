// Run with Node 18+ while serve_webgl.py is running.
import assert from "node:assert/strict";
import { readdir } from "node:fs/promises";
import { Script } from "node:vm";

const root = "http://127.0.0.1:8765/";
const page = await fetch(root);
assert.equal(page.status, 200);
const html = await page.text();
const files = await readdir(new URL("../Builds/WebGL/Build/", import.meta.url));
for (const type of ["loader.js", "framework.js", "data", "wasm"]) {
    const file = files.find(name => name.replace(/\.(br|gz)$/, "").endsWith("." + type));
    assert.ok(file && html.includes(file), "Missing reference to " + type);
    const response = await fetch(root + "Build/" + file);
    assert.equal(response.status, 200);
    if (file.endsWith(".br")) assert.equal(response.headers.get("content-encoding"), "br");
    if (file.endsWith(".gz")) assert.equal(response.headers.get("content-encoding"), "gzip");
    const bytes = Buffer.from(await response.arrayBuffer());
    assert.ok(bytes.length > 0);
    if (type === "wasm") {
        assert.equal(response.headers.get("content-type"), "application/wasm");
        await WebAssembly.compile(bytes);
    } else if (type.endsWith("js")) {
        new Script(bytes.toString(), {filename: file});
    } else {
        assert.ok(bytes.subarray(0, 16).toString().startsWith("UnityWebData"));
    }
    console.log(file, bytes.length, "bytes decoded");
}
