const { copyFile, mkdir } = require("node:fs/promises");
const path = require("node:path");
const { withDangerousMod, withProjectBuildGradle } = require("expo/config-plugins");

const begin = "// Ghayl Android OpenSSL pin begin";
const end = "// Ghayl Android OpenSSL pin end";
const license = "OpenSSL-3.5.10-1.txt";

const pin = `${begin}
subprojects { fleetProject ->
  if (fleetProject.path == ':expo-sqlite' || fleetProject.path == ':app') {
    fleetProject.configurations.configureEach {
      resolutionStrategy.dependencySubstitution {
        substitute(module('io.github.ronickg:openssl:3.3.2-1')).using(module('io.github.ronickg:openssl:3.5.10-1'))
      }
    }
  }
}
${end}`;

function addOpenSslPin(contents) {
  const lineEnding = contents.includes("\r\n") ? "\r\n" : "\n";
  const block = pin.replaceAll("\n", lineEnding);
  const start = contents.indexOf(begin);
  const finish = contents.indexOf(end);
  if (start !== -1 || finish !== -1) {
    if (start === -1 || finish < start || contents.lastIndexOf(begin) !== start || contents.lastIndexOf(end) !== finish) {
      throw new Error("The generated Android OpenSSL pin has invalid markers.");
    }
    return contents.slice(0, start) + block + contents.slice(finish + end.length);
  }

  const applyExpo = /^apply plugin: ["']expo-root-project["']/m.exec(contents);
  if (!applyExpo) throw new Error("The Android root Gradle template has no Expo root plugin marker.");
  return contents.slice(0, applyExpo.index) + block + lineEnding + lineEnding + contents.slice(applyExpo.index);
}

module.exports = function withAndroidOpenSsl(config) {
  config = withProjectBuildGradle(config, (gradle) => {
    if (gradle.modResults.language !== "groovy") throw new Error("The Android OpenSSL pin requires a Groovy root Gradle file.");
    gradle.modResults.contents = addOpenSslPin(gradle.modResults.contents);
    return gradle;
  });

  return withDangerousMod(config, ["android", async (android) => {
    const destination = path.join(android.modRequest.platformProjectRoot, "app", "src", "main", "assets", "licenses");
    await mkdir(destination, { recursive: true });
    await copyFile(path.join(__dirname, "..", "licenses", license), path.join(destination, license));
    return android;
  }]);
};
