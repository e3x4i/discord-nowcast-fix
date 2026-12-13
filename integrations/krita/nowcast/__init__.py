from krita import Krita, Extension
try:
    from PyQt5.QtCore import QTimer
except ImportError:
    from PyQt6.QtCore import QTimer
# NOWCAST_PYTHON_WRITER

class Nowcast(Extension):
    def setup(self):
        self.timer = QTimer(self)
        self.timer.timeout.connect(self.tick)
        self.timer.start(5000)

    def createActions(self, window):
        pass

    def tick(self):
        doc = Krita.instance().activeDocument()
        if doc:
            publish('krita', os.path.basename(doc.fileName()) or 'Новый документ',
                    '{} × {} · {}'.format(doc.width(), doc.height(), doc.colorModel()))

Krita.instance().addExtension(Nowcast(Krita.instance()))
