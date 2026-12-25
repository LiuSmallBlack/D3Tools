// Run from the project root with an extracted Electron win32-x64 runtime and NSIS.
import fs from "node:fs";
import path from "node:path";
import { execFileSync } from "node:child_process";
import { createRequire } from "node:module";
const [work, destination] = process.argv.slice(2).map((x) => path.resolve(x));
const require = createRequire(path.join(work, "package.json"));
const { Resvg } = require("@resvg/resvg-js");
const { default: pngToIco } = require("png-to-ico");
const { NtExecutable, NtExecutableResource } = require("pe-library");
const { Data, Resource } = require("resedit");
const payload = path.join(work, "payload");
const resources = path.join(payload, "resources/app");
const source = path.join(work, "runtime");
fs.mkdirSync(resources, { recursive: true });
fs.cpSync(source, payload, {
  recursive: true,
  filter: (file) =>
    !["electron.exe", "default_app.asar"].includes(path.basename(file)),
});
for (const filename of [
  "index.html",
  "style.css",
  "app.js",
  "overlay.css", "overlay.js",
  "live.js",
  "model.js",
  "catalog.js",
  "icons.js",
  "themes.js",
  "followers.js",
  "assets",
])
  fs.cpSync(filename, path.join(resources, filename), { recursive: true });
for (const filename of ["main.cjs", "package.json"])
  fs.copyFileSync("windows/" + filename, path.join(resources, filename));
const svg =
  '<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 256 256"><rect width="256" height="256" fill="#11161e" rx="44"/><path d="M128 13L232 120 128 243 24 120Z" stroke="#a6814c" fill="#251e19" stroke-width="7"/><path fill="#eac485" d="M62 61L102 69 93 88 93 163 82 190 70 158 70 84Z M104 46L152 46 141 75 141 183 128 220 115 183 115 75Z M194 61L154 69 163 88 163 163 174 190 186 158 186 84Z"/></svg>';
const ico = await pngToIco(
  [16, 32, 48, 64, 128, 256].map((value) =>
    new Resvg(svg, { fitTo: { mode: "width", value } }).render().asPng(),
  ),
);
fs.writeFileSync(path.join(resources, "armory.ico"), ico);
const exe = NtExecutable.from(
  fs.readFileSync(path.join(source, "electron.exe")),
);
const res = NtExecutableResource.from(exe);
const group = Resource.IconGroupEntry.fromEntries(res.entries)[0];
Resource.IconGroupEntry.replaceIconsForResource(
  res.entries,
  group.id,
  group.lang,
  Data.IconFile.from(ico).icons.map((i) => i.data),
);
const ver = Resource.VersionInfo.fromEntries(res.entries)[0];
ver.setFileVersion(1, 4, 0, 0, 1033);
ver.setProductVersion(1, 4, 0, 0, 1033);
ver.setStringValues(
  { lang: 1033, codepage: 1200 },
  {
    FileDescription: "暗黑3配装工坊",
    ProductName: "D3 Armory",
    InternalName: "D3Armory",
    OriginalFilename: "D3Armory.exe",
    CompanyName: "D3 Armory",
  },
);
ver.outputToResourceEntries(res.entries);
res.outputResource(exe);
fs.writeFileSync(
  path.join(payload, "D3Armory.exe"),
  Buffer.from(exe.generate()),
);
const cleanup = path.join(work, "clean.nsh");
const commands = fs
  .readdirSync(payload, { recursive: true })
  .sort((a, b) => b.length - a.length)
  .map((file) => {
    const op = fs.statSync(path.join(payload, file)).isDirectory()
      ? "RMDir"
      : "Delete";
    return op + ' "$INSTDIR\\' + file.replaceAll("/", "\\") + '"';
  });
fs.writeFileSync(cleanup, commands.join("\n"));
const nsis = path.join(work, "nsis");
execFileSync(
  path.join(nsis, "mac/makensis"),
  [
    "-V2",
    "-INPUTCHARSET",
    "UTF8",
    "-DPAYLOAD=" + payload,
    "-DCLEANUP=" + cleanup,
    "-DDEST=" + destination,
    "windows/installer.nsi",
  ],
  { stdio: "inherit", env: { ...process.env, NSISDIR: nsis } },
);
