const { Plugin } = require("obsidian");
const fs = require("fs");
const path = require("path");
const bridge = __NOWCAST_JSON_PATH__;
module.exports = class Nowcast extends Plugin {
    onload() {
        const tick = () => {
            const note = this.app.workspace.getActiveFile();
            if (!note) return;
            const target = path.join(bridge, "obsidian.json");
            const temp = target + "." + process.pid + ".tmp";
            try {
                fs.mkdirSync(bridge, {recursive:true});
                fs.writeFileSync(temp, JSON.stringify({Title:note.name, State:this.app.vault.getName(), Updated:Date.now()}));
                fs.renameSync(temp, target);
            } catch (error) { console.debug("Nowcast:",error.code); }
        };
        this.registerInterval(window.setInterval(tick,5000));
        this.app.workspace.onLayoutReady(tick);
    }
};
