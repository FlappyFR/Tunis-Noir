"""Assemble la carte d'épaisseur commune des tissus. python tissus_composer.py (après une construction)"""
import os
import sys
sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), "tn_kit"))
import tissu                                                              # noqa: E402
tissu.composer()
