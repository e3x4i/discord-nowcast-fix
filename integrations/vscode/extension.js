'use strict';
const vscode = require('vscode'), fs = require('fs'), path = require('path');
const bridge = '__NOWCAST_BRIDGE__';
const started = Date.now();
const id = /cursor/i.test(vscode.env.appName) ? 'cursor' : /codium/i.test(vscode.env.appName) ? 'vscodium' : 'vs-code';
const target = path.join(bridge, id + '.json');
function publish() {
  if (!vscode.workspace.isTrusted) return;
  const editor = vscode.window.activeTextEditor, doc = editor && editor.document;
  const workspace = doc && vscode.workspace.getWorkspaceFolder(doc.uri);
  const project = (workspace && workspace.name) || vscode.workspace.name || 'Без проекта';
  const file = doc && doc.uri.scheme === 'file' ? path.basename(doc.fileName) : 'Новый файл';
  const state = [file, doc && doc.languageId, vscode.debug.activeDebugSession ? 'Отладка' : 'Редактирование'].filter(Boolean).join(' · ');
  try {
    fs.mkdirSync(bridge, {recursive:true});
    const tmp = target + '.' + process.pid + '.tmp';
    fs.writeFileSync(tmp, JSON.stringify({Title:project,State:state,Updated:Date.now(),Started:started,Paused:false})); fs.renameSync(tmp,target);
  } catch (_) { /* A stopped/uninstalled Nowcast must never interrupt editing. */ }
}
exports.activate = context => {
  publish(); const timer = setInterval(publish, 5000); context.subscriptions.push({dispose:()=>clearInterval(timer)});
  [vscode.window.onDidChangeActiveTextEditor,vscode.workspace.onDidChangeWorkspaceFolders,vscode.debug.onDidStartDebugSession,vscode.debug.onDidTerminateDebugSession].forEach(event=>context.subscriptions.push(event(publish)));
};
exports.deactivate = () => {};
