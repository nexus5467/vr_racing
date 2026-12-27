from pathlib import Path
src=Path("VR_Racing_R14_Playtest/Assets")
dest=Path(__file__).resolve().parents[1]/"Assets"
stream=Path("_Game/Environment/OceanTunnel/Scripts/OceanTunnelStreamer.cs")
code=(src/stream).read_text(encoding="utf8")
def edit(old,new):
    global code
    assert code.count(old)==1,old
    code=code.replace(old,new)
edit("using UnityEngine.SceneManagement;","using UnityEngine.SceneManagement;\nusing DiveTrace=VRRacing.Desktop.R161Trace;")
edit("            if (_loadDone && !_staggerStarted &&",'''            double waveGate=0;
            if (_loadDone && !_staggerStarted &&''')
edit("                StartCoroutine(ActivateUnderwaterBatchesStaggered());",'''                waveGate=DiveTrace.Now;
                var wave=_reservedWave;
                _reservedWave=null;
                DiveTrace.End("ocean.waveGate",waveGate,wave==null?0:1);
                StartCoroutine(wave??ActivateUnderwaterBatchesStaggered(false));
                DiveTrace.End("ocean.waveYield",waveGate,_queued);''')
edit('''                SetOceanUnderwaterOnlyObjects(false);
            }
        }

        IEnumerator LoadOceanAsync()''','''                SetOceanUnderwaterOnlyObjects(false);
            }
            if(waveGate>0)DiveTrace.WaveLate(waveGate);
        }

        IEnumerator LoadOceanAsync()''')
edit("            // Include the fixed tunnel",'''            // R14.39. Prime the actual iterator during grid warmup. Advance
            // only to its reservation point, without starting a Unity coroutine.
            // No token, player, queue or root state is captured before the gate.
            var wave=ActivateUnderwaterBatchesStaggered(true);
            if(wave.MoveNext())_reservedWave=wave;
            // Include the fixed tunnel''')
edit("            public int index;","            public int index,rootIndex;")
edit("new Pending{go=go,distance=distance,index=", "new Pending{go=go,distance=distance,rootIndex=_planRoot,index=")
edit("""        IEnumerator ActivateUnderwaterBatchesStaggered()
        {
            int token=""","""        IEnumerator _reservedWave;
        IEnumerator ActivateUnderwaterBatchesStaggered(bool reserve)
        {
            // A pre-advanced iterator resumes here on StartCoroutine. A late
            // load or return visit enters directly, with no extra frame.
            if(reserve)yield return null;
            int token=""")
edit("""                var begin=System.Diagnostics.Stopwatch.GetTimestamp();
                root.SetActive(true);""","""                double rootStamp=i==0?DiveTrace.Now:0;
                var begin=System.Diagnostics.Stopwatch.GetTimestamp();
                root.SetActive(true);""")
edit("""                        var g=_pending[k].go;
                        if(!g || g.transform.parent!=parent || !parent.gameObject.activeInHierarchy)continue;
                        var item=_pending[k];_pending[k]=default;""","""                        // Skip unrelated siblings using the planning pass.
                        // Recheck the actual hierarchy before every early wake.
                        var item=_pending[k];
                        if(item.rootIndex!=i)continue;
                        var g=item.go;
                        if(!g || g.transform.parent!=parent || !parent.gameObject.activeInHierarchy)continue;
                        _pending[k]=default;""")
edit('''                rootPeak=System.Math.Max(rootPeak,1000000.0*(System.Diagnostics.Stopwatch.GetTimestamp()-begin)/System.Diagnostics.Stopwatch.Frequency);
                yield return null;''','''                rootPeak=System.Math.Max(rootPeak,1000000.0*(System.Diagnostics.Stopwatch.GetTimestamp()-begin)/System.Diagnostics.Stopwatch.Frequency);
                if(rootStamp>0)DiveTrace.End("ocean.waveRoot",rootStamp,i);
                yield return null;''')
(dest/stream).write_text(code,encoding="utf8")
