"""Air and paint over a traced frame: mist by height and distance, the volcano behind, tone, a brush, fine ink.
    python tools/corner/air.py frame.exr out.png [--hour dawn] [--plain]"""
import sys, os, math, numpy as np
from scipy import ndimage as nd
import OpenImageIO as oiio
