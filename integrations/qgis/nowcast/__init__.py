from qgis.core import QgsProject
from qgis.PyQt.QtCore import QTimer
# NOWCAST_PYTHON_WRITER

class Nowcast:
    def initGui(self):
        self.timer = QTimer()
        self.timer.timeout.connect(self.tick)
        self.timer.start(5000)

    def unload(self):
        self.timer.stop()

    def tick(self):
        project = QgsProject.instance()
        publish('qgis', os.path.basename(project.fileName()) or 'Новый проект',
                '{} слоёв · {}'.format(len(project.mapLayers()), project.crs().authid()))

def classFactory(iface):
    return Nowcast()
