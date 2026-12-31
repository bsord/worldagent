"""Read-only plaintext file for one approved Windows producer request."""
import ctypes as c
from pathlib import Path
import stat
import sys

from candidate_stream import InvalidStream, require, valid_key

LIMIT = 517


def location():
    require(sys.platform == "win32", "Windows user profile required")
    folder = c.create_unicode_buffer(260)
    shell = c.WinDLL("shell32.dll", winmode=0x800)
    # CSIDL_LOCAL_APPDATA, no creation, no environment or configurable path.
    require(shell.SHGetFolderPathW(None, 28, None, 0, folder) == 0 and folder.value,
            "Local profile unavailable")
    root = Path(folder.value)
    require(root.is_absolute() and not root.drive.startswith("\\\\"), "Local profile required")
    return root / "QuestWorldPrototype" / "openai-key.txt"


def load():
    try:
        path = location()
        for entry in (path.parent, path):
            info = entry.lstat()
            require(not info.st_file_attributes & stat.FILE_ATTRIBUTE_REPARSE_POINT,
                    "Linked file or directory refused")
        require(stat.S_ISREG(info.st_mode) and info.st_nlink == 1, "Regular file required")
        with path.open("rb") as file:
            data = file.read(LIMIT+1)
        # A single ASCII value, optional UTF-8 BOM and one optional line ending.
        require(0 < len(data) <= LIMIT, "Invalid file size")
        text = data.decode("utf-8-sig")
        if text.endswith("\r\n"):
            text = text[:-2]
        elif text.endswith("\n"):
            text = text[:-1]
        return valid_key(text)
    except Exception:
        raise InvalidStream("Private text file missing, invalid or unavailable to this user") from None
