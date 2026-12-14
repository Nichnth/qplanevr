#!/usr/bin/env bash
# Starts the ArduPlane quadplane SITL for the VR trainer (run inside WSL Ubuntu).
# No --map: the map window costs CPU and made the game lag.
# No --console: one window less to run. MAVProxy can start to lag in long sessions, so restart SITL before a new one.
# Messages still appear in this terminal; pass  --console  to get the window back.
# Extra arguments are passed on to sim_vehicle.py, e.g.  -w  to wipe the saved parameters.
set -e
mkdir -p "$HOME/sitl-run"
cd "$HOME/sitl-run"
exec sim_vehicle.py -v ArduPlane -f quadplane -L CMAC --no-wsl2-network \
    --out 127.0.0.1:14551 \
    --add-param-file="$HOME/trainer-sitl/params/trainer.parm" "$@"
