"""Run the release tools of one version again for the next.

A release that keeps the rules, the save structure and the package layout of the one before needs the same checks with other
names. `again` executes the source of a tool a second time as a module of its own, so the constants of the new release never
reach the tool of the old one. tools/v118_*.py, package_v118.py, replay_v118.py and publish_v118_release.py are made this way
from the V1.1.7 tools, and those of V1.1.9 from the V1.1.8 ones; each contains only what differs.
"""
import importlib.util
import sys
from pathlib import Path

HERE = Path(__file__).resolve().parent


def again(package, source, name, **imports):
    """tools/<source>.py as the new module <name>. Where it imports a tool named in `imports` it gets that module instead.

    `package` is the __package__ of the caller: the tools are imported as tools.<name> by the tests and as <name> by a script."""
    prefix = package + "." if package else ""
    spec = importlib.util.spec_from_file_location(prefix + name, HERE / (source + ".py"))
    module = importlib.util.module_from_spec(spec)
    parent, missing = sys.modules.get(package) if package else None, object()
    modules = {key: sys.modules.get(prefix + key, missing) for key in imports}
    names = {key: getattr(parent, key, missing) for key in imports} if parent else {}
    try:
        for key, value in imports.items():
            sys.modules[prefix + key] = value
            if parent:
                setattr(parent, key, value)
        spec.loader.exec_module(module)
    finally:
        for key, value in modules.items():
            if value is missing:
                del sys.modules[prefix + key]
            else:
                sys.modules[prefix + key] = value
        for key, value in names.items():
            if value is missing:
                delattr(parent, key)
            else:
                setattr(parent, key, value)
    # A tool that was itself made this way has put the module it is in its place (finish).
    return sys.modules.pop(prefix + name, module)


def finish(module, name, doc):
    """Take the place of the calling script: run it, or become the module that was imported."""
    module.__doc__ = doc
    if name == "__main__":
        module.main()
    else:
        sys.modules[name] = module
