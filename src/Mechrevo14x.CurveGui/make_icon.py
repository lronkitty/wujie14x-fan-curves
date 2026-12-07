from pathlib import Path
import struct

from PyQt6.QtCore import QBuffer, QIODevice, QPointF, QRectF, Qt
from PyQt6.QtGui import QColor, QImage, QLinearGradient, QPainter, QPainterPath, QPen


def draw(size):
    image = QImage(size, size, QImage.Format.Format_ARGB32)
    image.fill(Qt.GlobalColor.transparent)
    with QPainter(image) as painter:
        painter.setRenderHint(QPainter.RenderHint.Antialiasing)
        painter.scale(size / 128, size / 128)
        painter.setPen(Qt.PenStyle.NoPen)
        gradient = QLinearGradient(12, 2, 110, 128)
        gradient.setColorAt(0, QColor("#147e86"))
        gradient.setColorAt(1, QColor("#173256"))
        painter.setBrush(gradient)
        painter.drawRoundedRect(QRectF(3, 3, 122, 122), 27, 27)
        painter.setBrush(QColor("#113f55"))
        painter.drawEllipse(QRectF(19, 19, 90, 90))
        painter.translate(64, 64)
        painter.setBrush(QColor("#b7f3e8"))
        blade = QPainterPath(QPointF(-6, -9))
        blade.cubicTo(-19, -22, -14, -42, 5, -40)
        blade.cubicTo(23, -38, 20, -24, 10, -17)
        blade.cubicTo(4, -12, 5, -10, 5, -8)
        blade.closeSubpath()
        for _ in range(3):
            painter.drawPath(blade)
            painter.rotate(120)
        painter.setBrush(QColor("#effff9"))
        painter.drawEllipse(QPointF(0, 0), 9, 9)
        painter.setBrush(Qt.BrushStyle.NoBrush)
        painter.setPen(QPen(QColor("#79cfc8"), 2))
        painter.drawEllipse(QPointF(0, 0), 44, 44)
    buffer = QBuffer()
    buffer.open(QIODevice.OpenModeFlag.WriteOnly)
    image.save(buffer, "PNG")
    return bytes(buffer.data())


if __name__ == "__main__":
    sizes = (16, 24, 32, 48, 64, 128, 256)
    images = [draw(size) for size in sizes]
    header = struct.pack("<3H", 0, 1, len(sizes))
    offset = 6 + 16 * len(sizes)
    for size, image in zip(sizes, images):
        header += struct.pack("<4B2H2I", size % 256, size % 256, 0, 0, 1, 32, len(image), offset)
        offset += len(image)
    Path(__file__).with_name("wujie-fan.ico").write_bytes(header + b"".join(images))
