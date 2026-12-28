"""Create a local p1.1.9 player ZIP from a gated Unity build and its native .buildreport (checks of tools/package_v117.py).

python tools/package_v119.py --platform windows --build-report evidence/v119/unity/build-windows-....json
"""
if __package__:
    from . import v119_delivery as delivery
    from .release_again import again, finish
else:
    import v119_delivery as delivery
    from release_again import again, finish

finish(again(__package__, "package_v118", "package_v119_base", v118_delivery=delivery), __name__, __doc__)
