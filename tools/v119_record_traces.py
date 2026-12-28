"""The nine runs the packaged p1.1.9 replays. The configuration and the rules are those of p1.1.8, so the recordings are too.

python tools/v119_record_traces.py check --replay  complete, of the live configuration, and the simulator writes them again byte for byte
python tools/v119_record_traces.py record          only after a change of the configuration
"""
if __package__:
    from . import replay_v119 as replay
    from .release_again import again, finish
else:
    import replay_v119 as replay
    from release_again import again, finish

finish(again(__package__, "v118_record_traces", "v119_record_traces_base", replay_v118=replay), __name__, __doc__)
