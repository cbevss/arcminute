"""Zips the contents of a folder in a fixed order: zip_folder.py <folder> <zip>."""
import os, sys, zipfile
root, out = sys.argv[1:]
files = sorted(os.path.join(d, f) for d, _, fs in os.walk(root) for f in fs)
with zipfile.ZipFile(out, "w", zipfile.ZIP_DEFLATED, compresslevel=9) as z:
    for f in files: z.write(f, os.path.relpath(f, root).replace(os.sep, "/"))
