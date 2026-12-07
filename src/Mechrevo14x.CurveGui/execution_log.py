import logging
from logging.handlers import RotatingFileHandler
from pathlib import Path
import os


def default_log_path():
    return Path(os.environ["LOCALAPPDATA"]) / "Mechrevo14x" / "execution.log"


class ExecutionLog:
    def __init__(self, path):
        self.path = path
        self.logger = None
        if path is not None:
            try:
                path.parent.mkdir(parents=True, exist_ok=True)
                handler = RotatingFileHandler(path, maxBytes=512 * 1024, backupCount=2, encoding="utf-8")
            except OSError:
                return
            handler.setFormatter(logging.Formatter("%(asctime)s %(process)d %(message)s", "%Y-%m-%d %H:%M:%S"))
            self.logger = logging.Logger("Mechrevo14x")
            self.logger.addHandler(handler)

    def event(self, stage, message=""):
        if self.logger is not None:
            self.logger.info("%s %s", stage, str(message).replace("\r", "\\r").replace("\n", "\\n"))

    def close(self):
        if self.logger is not None:
            for handler in self.logger.handlers:
                handler.close()
