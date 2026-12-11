import os
import struct
from pathlib import Path
os.environ["QT_QPA_PLATFORM"] = "offscreen"
from PySide6.QtCore import QBuffer, QIODevice, QRectF, Qt
from PySide6.QtGui import QColor, QGuiApplication, QImage, QPainter, QPen
app = QGuiApplication([])
sizes = (16, 24, 32, 48, 64, 128, 256)
images = []
for size in sizes:
    image = QImage(size, size, QImage.Format.Format_ARGB32_Premultiplied)
    image.fill(Qt.GlobalColor.transparent)
    p = QPainter(image)
    p.setRenderHint(QPainter.RenderHint.Antialiasing)
    p.scale(size / 64, size / 64)
    p.setPen(Qt.PenStyle.NoPen)
    p.setBrush(QColor("#2B2937"))
    p.drawRoundedRect(QRectF(1, 1, 62, 62), 19, 19)
    for color, length in [("#534b66", 270), ("#C5A1FF", 175)]:
        pen = QPen(QColor(color), 5.5)
        pen.setCapStyle(Qt.PenCapStyle.RoundCap)
        p.setPen(pen)
        p.drawArc(QRectF(11, 11, 42, 42), -135 * 16, -length * 16)
    p.setBrush(QColor("#B5DBF6"))
    p.setPen(Qt.PenStyle.NoPen)
    p.drawEllipse(QRectF(27.5, 27.5, 9, 9))
    p.end()
    buffer = QBuffer()
    buffer.open(QIODevice.OpenModeFlag.WriteOnly)
    image.save(buffer, "PNG")
    images.append(bytes(buffer.data()))
offset = 6 + 16 * len(sizes)
header = bytearray(struct.pack("<HHH", 0, 1, len(sizes)))
for size, bitmap in zip(sizes, images):
    header.extend(struct.pack("<BBBBHHII", size % 256, size % 256, 0, 0, 1, 32, len(bitmap), offset))
    offset += len(bitmap)
Path(__file__).with_name("Orbit.ico").write_bytes(header + b"".join(images))
