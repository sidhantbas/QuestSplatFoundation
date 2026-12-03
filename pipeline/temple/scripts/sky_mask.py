#!/usr/bin/env python3
"""Conservative sky mask of a real photo (library for deblob.py): bright, low-saturation, smooth pixels connected to
the top image border, eroded by a few pixels so pose misalignment (1-2 px) never puts building edges into the sky.
sky_mask(img_float_hxwx3) -> bool HxW."""
import numpy as np
from scipy import ndimage


def sky_mask(im, min_lum=0.60, max_sat=0.16, max_grad=0.035, erode=4):
    lum = im.mean(2)
    sat = im.max(2) - im.min(2)
    blue_ok = im[..., 2] >= im[..., 0] - 0.02           # sky is neutral or bluish, never warm (stone is warm)
    g = ndimage.gaussian_filter(lum, 1.0)
    grad = np.hypot(ndimage.sobel(g, 0), ndimage.sobel(g, 1)) / 8.0
    cand = (lum >= min_lum) & (sat <= max_sat) & blue_ok & (ndimage.maximum_filter(grad, 5) <= max_grad)
    lab, n = ndimage.label(cand)
    top = np.unique(lab[:3, :]); top = top[top > 0]
    sky = np.isin(lab, top)
    sky = ndimage.binary_closing(sky, np.ones((5, 5), bool))
    sky = ndimage.binary_fill_holes(sky | ~np.pad(np.ones((sky.shape[0] - 2, sky.shape[1] - 2), bool), 1)) & sky | sky
    return ndimage.binary_erosion(sky, np.ones((2 * erode + 1, 2 * erode + 1), bool))
