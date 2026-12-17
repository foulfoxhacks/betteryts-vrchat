// Keeps the packages and the VPM listing in step. VCC only sees released versions, so a package change
// needs a new version; merging it to main publishes the release the listing indexes.
//
//   node tools/version.mjs            # check (CI): fails if a released version's packages were changed
//   node tools/version.mjs 1.2.0      # set this version everywhere and date the "Unreleased" changelogs

import { execFileSync } from "node:child_process";
import { readdirSync, readFileSync, writeFileSync } from "node:fs";
import { join } from "node:path";
import { fileURLToPath } from "node:url";

const ROOT = fileURLToPath(new URL("..", import.meta.url));
const SIBLING = "com.foulfoxhacks.";
const packages = readdirSync(join(ROOT, "Packages"), { withFileTypes: true })
	.filter((d) => d.isDirectory() && d.name.startsWith(SIBLING))
	.map((d) => ({ name: d.name, json: join(ROOT, "Packages", d.name, "package.json"), log: join(ROOT, "Packages", d.name, "CHANGELOG.md") }));
const read = (path) => readFileSync(path, "utf8").replace(/\r\n/g, "\n");
const git = (...args) => execFileSync("git", args, { cwd: ROOT, encoding: "utf8" }).trim();
const VERSION = /^\d+\.\d+\.\d+$/;

const next = process.argv[2];
if (next) {
	if (!VERSION.test(next)) throw new Error(`Not a version: ${next}`);
	const today = new Date().toISOString().slice(0, 10);
	for (const p of packages) {
		writeFileSync(p.json, read(p.json)
			.replace(/("version": )"[^"]+"/, `$1"${next}"`)
			.replace(/("com\.foulfoxhacks\.[\w.]+": )"[^"]+"/g, `$1"^${next}"`));
		const log = read(p.log);
		if (log.includes(`## ${next} `)) continue;
		const heading = `## ${next} (${today})\n`;
		writeFileSync(p.log, log.includes("## Unreleased\n")
			? log.replace("## Unreleased\n", heading)
			: log.replace("# Changelog\n", `# Changelog\n\n${heading}\n- No changes; version bumped with the other FoulFoxHacks packages.\n`));
	}
}

const errors = [];
const version = JSON.parse(read(packages[0].json)).version;
if (!VERSION.test(version)) errors.push(`${version} isn't a version like 1.2.0.`);
for (const p of packages) {
	const pkg = JSON.parse(read(p.json));
	if (pkg.version !== version) errors.push(`${p.name} is ${pkg.version}, the others ${version}.`);
	// The packages call each other's newest code, so an older sibling must not satisfy a dependency.
	for (const [dep, range] of Object.entries(pkg.vpmDependencies ?? {})) {
		if (dep.startsWith(SIBLING) && range !== `^${version}`) errors.push(`${p.name} must depend on ${dep} ^${version}, not ${range}.`);
	}
	const log = read(p.log);
	if (!log.includes(`## ${version} `)) errors.push(`${p.name}'s CHANGELOG.md has no "${version}" entry.`);
	if (log.includes("## Unreleased")) errors.push(`${p.name}'s CHANGELOG.md still says "Unreleased".`);
}
if (git("tag", "--list", `v${version}`)) {
	const changed = git("diff", "--name-only", `v${version}`, "--", "Packages");
	if (changed) errors.push(`${version} is already released, so VCC would never offer these changes:\n${changed}`);
}
if (errors.length) {
	console.error(errors.map((e) => `::error::${e.replaceAll("\n", "%0A")}`).join("\n"));
	console.error("Run: node tools/version.mjs <new version>");
	process.exit(1);
}
console.log(version);
