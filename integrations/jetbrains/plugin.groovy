import com.intellij.openapi.Disposable
import com.intellij.openapi.fileEditor.FileEditorManager
import com.intellij.openapi.project.ProjectManager
import com.intellij.openapi.util.Disposer
import com.intellij.openapi.wm.IdeFocusManager
import groovy.json.JsonOutput
import java.nio.file.Files
import java.nio.file.Paths
import java.nio.file.StandardCopyOption
import javax.swing.Timer

def dir = Paths.get(__NOWCAST_JSON_PATH__)
def id = '__NOWCAST_ADAPTER__'
def timer = new Timer(5000, {
    def project = IdeFocusManager.globalInstance.lastFocusedFrame?.project
    if (!project || project.disposed) return
    def file = FileEditorManager.getInstance(project).selectedFiles.find()
    if (!file) return
    def payload = [Title:project.name, State:file.name + ' · ' + file.fileType.name, Updated:System.currentTimeMillis()]
    def temp = Files.createTempFile(dir, id, '.tmp')
    try {
        Files.write(temp, JsonOutput.toJson(payload).getBytes('UTF-8'))
        Files.move(temp,dir.resolve(id+'.json'),StandardCopyOption.REPLACE_EXISTING)
    } finally { Files.deleteIfExists(temp) }
} as java.awt.event.ActionListener)
Disposer.register(pluginDisposable, { timer.stop() } as Disposable)
timer.start()
