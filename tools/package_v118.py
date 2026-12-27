"""Create a local p1.1.8 player ZIP from a gated Unity build and its native .buildreport (checks of tools/package_v117.py).

python tools/package_v118.py --platform windows --build-report evidence/v118/unity/build-windows-....json
"""
if __package__:
    from . import v118_delivery as delivery
    from .release_again import again, finish
else:
    import v118_delivery as delivery
    from release_again import again, finish

finish(again(__package__, "package_v117", "package_v118_base", v117_delivery=delivery), __name__, __doc__)
