"""Exit code 0 when a built game assembly still holds the scripted-player steps, 1 when it does not."""
import sys
data = open(sys.argv[1], "rb").read()
sys.exit(0 if "--shots".encode("utf-16-le") in data or b"\0Shots\0" in data else 1)
