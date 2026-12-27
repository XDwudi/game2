"""Record the nine runs the packaged p1.1.8 replays, again after every change of the configuration.

python tools/v118_record_traces.py record          choose seeds, record twice, verify, write evidence/v118/balance/
python tools/v118_record_traces.py check           the written files are complete and belong to the live configuration
python tools/v118_record_traces.py check --replay  the same, and the simulator writes every file again byte for byte

The recorder is tools/v117_record_traces.py. The rules are those of p1.1.7, so the recordings carry its name (p117_*.json).
"""
if __package__:
    from . import replay_v118 as replay
    from .release_again import again, finish
else:
    import replay_v118 as replay
    from release_again import again, finish

finish(again(__package__, "v117_record_traces", "v118_record_traces_base", replay_v117=replay), __name__, __doc__)
