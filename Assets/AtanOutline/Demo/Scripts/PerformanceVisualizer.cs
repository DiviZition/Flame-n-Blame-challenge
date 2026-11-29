using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using UnityEngine;
using AtanOutline.Rendering;
using UnityEngine.Rendering.Universal;

namespace AtanOutline.Demo
{
    public class PerformanceVisualizer : MonoBehaviour
    {
        [Header("Outline Feature (assign in Inspector)")]
        public ScriptableRendererFeature renderFeature;

        [Header("Duration of each sample phase (seconds)")]
        public float sampleDuration = 5f;

        [Header("Delay before each measurement phase (seconds)")]
        public float preMeasureDelay = 2f;

        [Header("List of GameObjects to test (assign in Inspector)")]
        public List<GameObject> testObjects;

        // Base folder (absolute) where numbered subfolders will be created.
        // Using Application.dataPath so it resolves to something like: <Project>/Assets/PerformanceResults
        private static readonly string BasePath = @"C:\Users\Marku\Documents\Var\AtanOutline";

        // Temporary lists to collect per‐frame data in each phase
        private List<float> timesDisabled  = new List<float>();
        private List<float> fpsDisabled    = new List<float>();
        private List<float> timesEnabled   = new List<float>();
        private List<float> fpsEnabled     = new List<float>();

        private void Start()
        {
            // 1) Disable VSync so we measure raw FPS
            QualitySettings.vSyncCount = 0;
            // 2) Remove any frame‐rate cap (run as fast as possible)
            Application.targetFrameRate = -1;

            // Kick off the measurement coroutine
            StartCoroutine(RunMeasurements());
        }

        private IEnumerator RunMeasurements()
        {
            // Ensure BasePath exists
            if (!Directory.Exists(BasePath))
                Directory.CreateDirectory(BasePath);

            // Determine the next numerical index by scanning existing subfolders
            string[] existingDirs = Directory.GetDirectories(BasePath);
            int maxIndex = 0;
            foreach (string dir in existingDirs)
            {
                string name = Path.GetFileName(dir);
                if (int.TryParse(name, out int n) && n > maxIndex)
                    maxIndex = n;
            }

            int nextIndex = maxIndex + 1;
            string currentFolder = Path.Combine(BasePath, nextIndex.ToString());
            Directory.CreateDirectory(currentFolder);

            UnityEngine.Debug.Log($"[PerformanceVisualizer] Creating folder: {currentFolder}");

            // Prepare a single CSV file for everything
            string csvPath = Path.Combine(currentFolder, "PerformanceResults.csv");
            using (StreamWriter writer = new StreamWriter(csvPath, false))
            {
                // Write CSV header
                writer.WriteLine("ObjectName,OutlineEnabled,Time,FPS");

                // Loop over each GameObject in testObjects
                foreach (GameObject obj in testObjects)
                {
                    if (obj == null)
                    {
                        UnityEngine.Debug.LogWarning($"[PerformanceVisualizer] Skipping a null GameObject in testObjects.");
                        continue;
                    }

                    // Disable all testObjects first
                    foreach (GameObject to in testObjects)
                    {
                        if (to != null)
                            to.SetActive(false);
                    }

                    // Activate only the current object
                    obj.SetActive(true);
                    string objName = obj.name;

                    // --- PHASE 1: Outline Feature Disabled for this object ---
                    renderFeature.SetActive(false);
                    yield return new WaitForSecondsRealtime(preMeasureDelay);
                    yield return StartCoroutine(MeasurePhase(false, timesDisabled, fpsDisabled));

                    // Write out all "outline disabled" rows for this object
                    for (int i = 0; i < timesDisabled.Count; i++)
                    {
                        // OutlineEnabled = 0
                        writer.WriteLine($"{objName},0,{timesDisabled[i]:F4},{fpsDisabled[i]:F2}");
                    }

                    // --- PHASE 2: Outline Feature Enabled for this object ---
                    renderFeature.SetActive(true);
                    yield return new WaitForSecondsRealtime(preMeasureDelay);
                    yield return StartCoroutine(MeasurePhase(true, timesEnabled, fpsEnabled));

                    // Write out all "outline enabled" rows for this object
                    for (int i = 0; i < timesEnabled.Count; i++)
                    {
                        // OutlineEnabled = 1
                        writer.WriteLine($"{objName},1,{timesEnabled[i]:F4},{fpsEnabled[i]:F2}");
                    }

                    // Deactivate current object before moving on
                    obj.SetActive(false);
                }

                // (StreamWriter is closed automatically here by 'using'.)
            }

            UnityEngine.Debug.Log($"[PerformanceVisualizer] Single CSV written to:\n  {csvPath}");

            // Invoke the external Python script (plot_performance.py) that must already exist
            // in BasePath (e.g. Assets/PerformanceResults/plot_performance.py)
            string pythonExe = "python";
            string pythonScriptPath = Path.Combine(BasePath, "plot_performance.py");
            if (!File.Exists(pythonScriptPath))
            {
                UnityEngine.Debug.LogError($"[PerformanceVisualizer] Could not find Python script at:\n  {pythonScriptPath}");
            }
            else
            {
                // We pass one argument: the full path of the newly created folder
                ProcessStartInfo psi = new ProcessStartInfo
                {
                    FileName = pythonExe,
                    Arguments = $"\"{pythonScriptPath}\" \"{currentFolder}\"",
                    WorkingDirectory = BasePath,
                    CreateNoWindow = true,
                    UseShellExecute = false,
                    RedirectStandardOutput = true,
                    RedirectStandardError  = true
                };

                try
                {
                    using (Process proc = Process.Start(psi))
                    {
                        // Read Python's stdout/stderr and log them in Unity’s console
                        string stdout = proc.StandardOutput.ReadToEnd();
                        string stderr = proc.StandardError.ReadToEnd();
                        proc.WaitForExit();

                        if (!string.IsNullOrEmpty(stdout))
                            UnityEngine.Debug.Log($"[Python stdout]:\n{stdout}");
                        if (!string.IsNullOrEmpty(stderr))
                            UnityEngine.Debug.LogError($"[Python stderr]:\n{stderr}");
                    }
                }
                catch (Exception ex)
                {
                    UnityEngine.Debug.LogError($"[PerformanceVisualizer] Failed to launch Python: {ex.Message}");
                }
            }

            // Finally, quit the application (does nothing in the Editor, but closes a standalone build)
            Application.Quit();
        }

        /// <summary>
        /// Collects per‐frame timestamps and FPS (using unscaledDeltaTime) for exactly sampleDuration seconds.
        /// </summary>
        private IEnumerator MeasurePhase(bool enable, List<float> timeList, List<float> fpsList)
        {
            renderFeature.SetActive(enable);
            timeList.Clear();
            fpsList.Clear();

            float elapsed = 0f;
            while (elapsed < sampleDuration)
            {
                // Record “real‐time since phase start” and “FPS this frame”
                timeList.Add(elapsed);
                float dt = Time.unscaledDeltaTime;
                float fpsThisFrame = (dt > 0f) ? (1f / dt) : 0f;
                fpsList.Add(fpsThisFrame);

                yield return null;
                elapsed += Time.unscaledDeltaTime;
            }
        }
    }
}
