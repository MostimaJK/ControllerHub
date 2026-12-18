"""Build a solid archive and the matching ordered, per-file integrity manifest."""
from pathlib import Path
import hashlib
import lzma
import sys
import tarfile

root, archive, manifest = map(Path, sys.argv[1:4])
runtime = sys.argv[4]

# Standalone DS4Windows editor, unused backends, diagnostics and WinForms.
# The portable bootstrap uses the OS .NET Framework, separate from this runtime.
unused = {
    "BouncyCastle.Cryptography.dll", "Microsoft.DiaSymReader.Native.amd64.dll",
    "createdump.exe", "mscordbi.dll", "WindowsFormsIntegration.dll",
    "System.Design.dll", "System.Drawing.Design.dll", "NAudio.WinForms.dll",
    "Microsoft.VisualBasic.Forms.dll", "Microsoft.Web.WebView2.WinForms.dll",
    "ICSharpCode.AvalonEdit.dll", "DotNetProjects.Wpf.Extended.Toolkit.dll",
    "MdXaml.dll", "MdXaml.Plugins.dll", "Ookii.Dialogs.Wpf.dll",
}

def include(path):
    if path.name.endswith(".resources.dll") and not path.parent.name.startswith("zh"):
        return False
    if path.parent == root:
        if path.name in unused or path.name.startswith(("System.Windows.Forms.", "mscordaccore")):
            return False
        if path.suffix == ".xml":
            return False
    return True

def digest(path):
    with path.open("rb") as stream:
        sha = hashlib.sha256()
        for chunk in iter(lambda: stream.read(1048576), b""):
            sha.update(chunk)
        return sha.hexdigest()

files = [p for p in root.rglob("*") if p.is_file() and include(p)]
files.sort(key=lambda p: (p.suffix, p.name, p.as_posix()))
entries = []
filters = [{"id": lzma.FILTER_X86}, {"id": lzma.FILTER_LZMA2, "preset": 6, "dict_size": 64 << 20}]
with lzma.open(archive, "wb", filters=filters) as out:
    with tarfile.open(fileobj=out, mode="w|") as tar:
        for path in files:
            name = path.relative_to(root).as_posix()
            if any(c in name for c in "\t\r\n"):
                raise ValueError(name)
            info = tarfile.TarInfo(name)
            info.size = path.stat().st_size
            with path.open("rb") as stream:
                tar.addfile(info, stream)
            entries.append(f"{digest(path)}\t{info.size}\t{name}")
manifest.write_text("\n".join([digest(archive), runtime, *entries]) + "\n", encoding="utf8")
print(f"{len(files)} files, {archive.stat().st_size:,} bytes compressed")
