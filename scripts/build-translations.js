// Build the browser translation file from the editable Arabic dictionary.
const fs = require("node:fs");
const path = require("node:path");
const vm = require("node:vm");

const root = path.resolve(__dirname, "..");
const dictionary = JSON.parse(fs.readFileSync(path.join(root, "translations/ar.json"), "utf8"));
const rules = fs.readFileSync(path.join(root, "translations/ar-rules.js"), "utf8").trim();

if (!dictionary || Array.isArray(dictionary) || Object.values(dictionary).some(value => typeof value !== "string")) {
    throw new Error("The Arabic dictionary must map English text to Arabic text.");
}
if (Object.entries(dictionary).some(([key, value]) => !key.trim() || key !== key.trim() || !value.trim())) {
    throw new Error("Arabic translation keys and values must be non-empty and keys must not have extra spaces.");
}

const output = `/* Arabic translations. Generated from translations/ar.json and translations/ar-rules.js. */\n` +
    `NX.i18n.dict = ${JSON.stringify(dictionary, null, 0)};\n${rules}\n`;

// Parse the generated rules and check examples with changing values before writing files.
const sandbox = { NX: { i18n: {} } };
vm.runInNewContext(output, sandbox);
const examples = [
    ["This booking is inside the 24-hour window. 50% (5.00 JOD) is kept as a late-cancellation fee and 5.00 JOD is refunded.", "حجزك ضمن نافذة الإلغاء"],
    ["This session starts in less than 12 hours. 50% (10.00 JOD) is kept as a late-cancellation fee and 10.00 JOD is refunded to your NEXUS wallet.", "تبدأ هذه الجلسة"],
    ["2 services requested", "الخدمات المطلوبة: 2"],
    ["3 open this week", "3 فترات متاحة هذا الأسبوع"]
];
for (const [source, expected] of examples) {
    const rule = sandbox.NX.i18n.rules.find(([pattern]) => pattern.test(source));
    if (!rule || !source.replace(rule[0], rule[1]).includes(expected)) {
        throw new Error(`A dynamic Arabic translation is missing or incorrect: ${source}`);
    }
}

fs.writeFileSync(path.join(root, "wwwroot/shared/js/i18n-ar.js"), output, "utf8");

console.log(`Built Arabic translations: ${Object.keys(dictionary).length} entries.`);
