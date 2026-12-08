using System;
using System.Diagnostics;
using System.IO;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace DigDeep.Editor
{
    // Handles both the Unity Build button and our menu/batch build methods.
    // Only a successful WebGL build can reach the deployment command.
    public sealed class CloudflareBuildHook : IPreprocessBuildWithReport, IPostprocessBuildWithReport
    {
        public int callbackOrder => 1000;
        const string Key="DigDeep.Cloudflare.Build.";
        public void OnPreprocessBuild(BuildReport report)
        {
            if(report.summary.platform!=BuildTarget.WebGL)return;
            UnityEditor.SessionState.SetInt(Key+"format",(int)PlayerSettings.WebGL.compressionFormat);
            UnityEditor.SessionState.SetBool(Key+"fallback",PlayerSettings.WebGL.decompressionFallback);
            UnityEditor.SessionState.SetBool(Key+"hash",PlayerSettings.WebGL.nameFilesAsHashes);
            UnityEditor.SessionState.SetBool(Key+"pending",true);
            PlayerSettings.WebGL.compressionFormat=WebGLCompressionFormat.Gzip;
            PlayerSettings.WebGL.decompressionFallback=true;
            PlayerSettings.WebGL.nameFilesAsHashes=true;
        }
        public void OnPostprocessBuild(BuildReport report)
        {
            if(report.summary.platform!=BuildTarget.WebGL)return;
            RestoreSettings();
            if(report.summary.result!=BuildResult.Succeeded&&report.summary.totalErrors>0)return;
            if(Environment.GetEnvironmentVariable("DIGDEEP_BUILD_ONLY")=="1")
            {
                UnityEngine.Debug.Log("DIGDEEP_WEB_BUILD_ONLY: automatic deployment explicitly disabled for this build.");
                return;
            }
            string project=Directory.GetParent(Application.dataPath).FullName;
            string output=Path.GetFullPath(report.summary.outputPath);
            string python=Environment.GetEnvironmentVariable("DIGDEEP_PYTHON");
            if(string.IsNullOrEmpty(python))
            {
                string bundled=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),".cache","codex-runtimes","codex-primary-runtime","dependencies","python","python.exe");
                python=File.Exists(bundled)?bundled:"python";
            }
            var info=new ProcessStartInfo{FileName=python,Arguments="-X utf8 \""+Path.Combine(project,"Tools","Deploy-Cloudflare.py")+"\" --build \""+output+"\"",WorkingDirectory=project,UseShellExecute=false,CreateNoWindow=true,RedirectStandardOutput=true,RedirectStandardError=true,StandardOutputEncoding=System.Text.Encoding.UTF8,StandardErrorEncoding=System.Text.Encoding.UTF8};
            using(var process=new Process{StartInfo=info})
            {
                process.OutputDataReceived+=(s,e)=>{if(!string.IsNullOrEmpty(e.Data))UnityEngine.Debug.Log(e.Data);};
                process.ErrorDataReceived+=(s,e)=>{if(!string.IsNullOrEmpty(e.Data))UnityEngine.Debug.LogWarning(e.Data);};
                process.Start();process.BeginOutputReadLine();process.BeginErrorReadLine();
                if(!process.WaitForExit(600000)){process.Kill();throw new BuildFailedException("Cloudflare deployment timed out. Existing public build is unchanged.");}
                process.WaitForExit();
                if(process.ExitCode!=0)throw new BuildFailedException("Web files were built, but automatic Cloudflare deployment failed. See the deployment warning. Existing public build is unchanged.");
            }
            UnityEngine.Debug.Log("DIGDEEP_WEB_BUILD_AND_AUTOMATIC_CLOUDFLARE_DEPLOY_SUCCESS");
        }
        public static void RestoreSettings()
        {
            if(!UnityEditor.SessionState.GetBool(Key+"pending",false))return;
            PlayerSettings.WebGL.compressionFormat=(WebGLCompressionFormat)UnityEditor.SessionState.GetInt(Key+"format",0);
            PlayerSettings.WebGL.decompressionFallback=UnityEditor.SessionState.GetBool(Key+"fallback",false);
            PlayerSettings.WebGL.nameFilesAsHashes=UnityEditor.SessionState.GetBool(Key+"hash",false);
            UnityEditor.SessionState.SetBool(Key+"pending",false);
        }
    }
}
