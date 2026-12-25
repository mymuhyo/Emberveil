#!/bin/bash
cd /content/job; bash setup.sh > setup.log 2>&1 && until grep -q FETCHED fetch.log; do sleep 3; done || { echo SETUP-FAILED > state; exit 1; }
. venv/bin/activate; mkdir -p out; SEED=${1:-7}
python make_a.py cut.png out/a $SEED > a.log 2>&1; echo "a exit $?" >> state
python make_b1.py cut.png out/b $SEED > b1.log 2>&1; echo "b1 exit $?" >> state
python make_b2.py cut.png out/b $SEED > b2.log 2>&1; echo "b2 exit $?" >> state
echo DONE >> state
