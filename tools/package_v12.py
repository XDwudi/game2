"""Create a local p1.2.0 player ZIP from a gated Unity build and its native .buildreport (checks of tools/package_v117.py).

python tools/package_v12.py --platform windows --build-report evidence/v12/unity/build-windows-....json
"""
if __package__:
    from . import v12_delivery as delivery
    from .release_again import again, finish
else:
    import v12_delivery as delivery
    from release_again import again, finish

finish(again(__package__, "package_v119", "package_v12_base", v119_delivery=delivery), __name__, __doc__)
