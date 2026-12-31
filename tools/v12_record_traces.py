"""Record the nine runs the packaged p1.2.0 replays, again after every change of the configuration (tools/v117_record_traces.py).

python tools/v12_record_traces.py record          choose seeds, record twice, verify, write evidence/v12/balance/
python tools/v12_record_traces.py check           the written files are complete and belong to the live configuration
python tools/v12_record_traces.py check --replay  the same, and the simulator writes every file again byte for byte
"""
if __package__:
    from . import replay_v12 as replay
    from .release_again import again, finish
else:
    import replay_v12 as replay
    from release_again import again, finish

finish(again(__package__, "v119_record_traces", "v12_record_traces_base", replay_v119=replay), __name__, __doc__)
