// Helpers for the WPF chart's tests (package TC-1): wrappers on the Wpf3D engine, scenes drawn through the relay, the folders of the WPF baselines,
// the failure of a GetBitmap that fell back to the 2D chart, and a forced render failure.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Threading;
using OpenPmsDental;
using SparksToothChart;
using SparksToothChart.Wpf3D;

namespace ToothChartImageTests {
	public static class WpfCharts {
		///<summary>The folder of the WPF chart's baselines on .NET Framework 4.8 x86: tests\ToothChartImageTests\Baselines\wpf-net48.</summary>
		public static string BaselinesWpf {
			get {
				return Path.Combine(TestPaths.ProjectFolder,"Baselines","wpf-net48");
			}
		}

		///<summary>The pictures the 64-bit .NET Framework 4.8 draws beyond the tolerances of the x86 baselines (TC-10, docs/port-notes/TC-10.md):
		///tests\ToothChartImageTests\Baselines\wpf-net48-x64, the same &lt;size&gt;\&lt;scene&gt;.png layout, and only those pictures (README.md there
		///says why each is there). Simple 2D's are in Baselines\simple2d-net48-x64.</summary>
		public static string BaselinesWpfX64 {
			get {
				return Path.Combine(TestPaths.ProjectFolder,"Baselines","wpf-net48-x64");
			}
		}

		///<summary>The WPF chart's baselines on .NET 10 x64 (S3b-5W, docs/port-notes/S3b-5W.md): tests\ToothChartImageTests\Baselines\wpf-net10-x64,
		///the same &lt;size&gt;\&lt;scene&gt;.png layout and the full set (every picture of Baselines\wpf-net48, recorded on .NET 10 x64), because
		///.NET draws WPF with another render DLL (wpfgfx_cor3, not wpfgfx_v0400). Simple 2D's are in Baselines\simple2d-net10-x64.</summary>
		public static string BaselinesWpfNet10X64 {
			get {
				return Path.Combine(TestPaths.ProjectFolder,"Baselines","wpf-net10-x64");
			}
		}

		///<summary>The Simple 2D chart's baselines on .NET 10 x64 (S3b-5W): tests\ToothChartImageTests\Baselines\simple2d-net10-x64, the full set.</summary>
		public static string Baselines2DNet10X64 {
			get {
				return Path.Combine(TestPaths.ProjectFolder,"Baselines","simple2d-net10-x64");
			}
		}

		///<summary>True when this process runs on .NET Framework (net48), false on .NET (net10 since stage 3b).</summary>
		public static bool IsNetFramework {
			get {
				return System.Runtime.InteropServices.RuntimeInformation.FrameworkDescription.StartsWith(".NET Framework",StringComparison.Ordinal);
			}
		}

		///<summary>True in a 64-bit .NET (not .NET Framework) process: the pictures are compared with the full .NET 10 x64 sets (S3b-5W).</summary>
		public static bool IsNet10X64 {
			get {
				return !IsNetFramework && Environment.Is64BitProcess;
			}
		}

		///<summary>The baseline a picture is compared with in this process, by runtime and bitness. On .NET x64 (S3b-5W): the picture of the same path
		///in the full .NET 10 x64 set of its baseline folder (Baselines\wpf-net48 to Baselines\wpf-net10-x64, Baselines\simple2d-net48 to
		///Baselines\simple2d-net10-x64), whether or not it exists, so a picture missing there fails as "no baseline" instead of passing against the
		///.NET Framework picture. On .NET Framework x64 (TC-10): the picture of the same path in the x64 set (Baselines\wpf-net48-x64,
		///Baselines\simple2d-net48-x64) when that set has it; otherwise the path as given. In a 32-bit .NET Framework process always the path as given.
		///The .txt beside the picture comes with it.</summary>
		public static string ForThisBitness(string pathBaseline) {
			if(!Environment.Is64BitProcess) {
				return pathBaseline;
			}
			string folderBaselines=Path.Combine(TestPaths.ProjectFolder,"Baselines")+"\\";
			if(!pathBaseline.StartsWith(folderBaselines,StringComparison.OrdinalIgnoreCase)) {
				return pathBaseline;
			}
			string relative=pathBaseline.Substring(folderBaselines.Length);
			int indexSlash=relative.IndexOf('\\');
			if(indexSlash<0) {
				return pathBaseline;
			}
			string set=relative.Substring(0,indexSlash);
			if(!set.Equals("wpf-net48",StringComparison.OrdinalIgnoreCase) && !set.Equals("simple2d-net48",StringComparison.OrdinalIgnoreCase)) {
				return pathBaseline;
			}
			if(IsNet10X64) {
				string setNet10=set.Equals("wpf-net48",StringComparison.OrdinalIgnoreCase)?"wpf-net10-x64":"simple2d-net10-x64";
				return Path.Combine(folderBaselines+setNet10,relative.Substring(indexSlash+1));
			}
			string pathX64=Path.Combine(folderBaselines+set+"-x64",relative.Substring(indexSlash+1));
			return File.Exists(pathX64)?pathX64:pathBaseline;
		}

		///<summary>The record of a picture on .NET Framework 4.8 x64 (TC-10), for the comparison of gallery G5 (S3b-5W): its copy in the x64 set
		///(Baselines\wpf-net48-x64, Baselines\simple2d-net48-x64) when that set has one, otherwise the x86 picture, which the 64-bit .NET Framework
		///draws within tolerance (the gate of TC-10's x64 run). pathNet48 is a path under Baselines\wpf-net48 or Baselines\simple2d-net48.</summary>
		public static string GetNet48X64Record(string pathNet48) {
			string folderBaselines=Path.Combine(TestPaths.ProjectFolder,"Baselines")+"\\";
			string relative=pathNet48.Substring(folderBaselines.Length);
			int indexSlash=relative.IndexOf('\\');
			string pathX64=Path.Combine(folderBaselines+relative.Substring(0,indexSlash)+"-x64",relative.Substring(indexSlash+1));
			return File.Exists(pathX64)?pathX64:pathNet48;
		}

		///<summary>A wrapper of the given size on the Wpf3D engine, as a caller would make one: size first, then the engine. Not shown.</summary>
		public static ToothChartWrapper CreateWrapper(Size size) {
			ToothChartWrapper wrapper=new ToothChartWrapper();
			wrapper.Size=size;
			wrapper.Engine=ToothChartEngine.Wpf3D;
			return wrapper;
		}

		public static ToothChartRelay CreateRelay(ToothChartWrapper wrapper) {
			ToothChartRelay relay=new ToothChartRelay();
			relay.SetToothChartWrapper(wrapper);
			return relay;
		}

		///<summary>The chart scenes the WPF chart draws in TC-1: every scene of kind Chart. The perio scenes (TC-7) are GetPerioScenes: each needs a
		///wrapper of its own.</summary>
		public static List<ChartScene> GetChartScenes() {
			return ChartScenes.GetAll().Where(x => x.Kind==ChartSceneKind.Chart).ToList();
		}

		///<summary>The perio scenes, which the WPF chart draws since TC-7, at 649x696 (ChartScenes.SizePerio). ResetTeeth keeps perio measures, so each
		///is drawn on a new wrapper (ForEachPerioScene).</summary>
		public static List<ChartScene> GetPerioScenes() {
			return ChartScenes.GetAll().Where(x => x.Kind==ChartSceneKind.Perio).ToList();
		}

		///<summary>Runs action for every perio scene with a new Wpf3D wrapper of the perio size and its relay, as FormPerioGraphical makes one per exam.
		///The action prepares the scene (Draw, or ChartScenes.Prepare). Call on an STA thread.</summary>
		public static void ForEachPerioScene(Action<ChartScene,ChartSize,ToothChartWrapper,ToothChartRelay> action) {
			foreach(ChartScene scene in GetPerioScenes()) {
				foreach(ChartSize chartSize in ChartScenes.GetSizes(scene)) {
					using ToothChartWrapper wrapper=CreateWrapper(chartSize.Size);
					action(scene,chartSize,wrapper,CreateRelay(wrapper));
				}
			}
		}

		///<summary>Every chart size of the chart scenes, standard sizes first, then the extra sizes in scene order (the recorder's order).</summary>
		public static List<ChartSize> GetChartSizes() {
			List<ChartSize> listSizes=new List<ChartSize>();
			foreach(ChartSize chartSize in ChartScenes.GetStandardSizes(ChartSceneKind.Chart).Concat(GetChartScenes().SelectMany(x => x.ListSizesExtra))) {
				if(!listSizes.Contains(chartSize)) {
					listSizes.Add(chartSize);
				}
			}
			return listSizes;
		}

		///<summary>Prepares the scene through the relay (ChartScenes.Prepare, as the program's callers do) and returns the wrapper's GetBitmap.</summary>
		public static Bitmap Draw(ToothChartRelay relay,ChartScene scene,ChartColorSet chartColorSet) {
			ChartScenes.Prepare(relay,scene,chartColorSet);
			return relay.GetBitmap();
		}

		///<summary>The scene the wrapper's data gives now (what GetBitmap renders).</summary>
		public static ToothScene BuildScene(ToothChartWrapper wrapper) {
			return ToothSceneBuilder.Build(wrapper.TcData);
		}

		///<summary>The path of a scene's WPF picture under a folder: &lt;folder&gt;\&lt;size&gt;\&lt;scene&gt;.png.</summary>
		public static string GetPicturePath(string folder,ChartSize chartSize,ChartScene scene) {
			return Path.Combine(folder,chartSize.FolderName,scene.Name+".png");
		}

		///<summary>Null when no fallback message was added since countBefore (ToothChartWrapper.GetCountFallbackMessages, taken before a GetBitmap);
		///otherwise the failure "&lt;name&gt;: the WPF render failed and GetBitmap returned the Simple 2D fallback: &lt;messages&gt;". A render that fails
		///leaves the wrapper's Engine at Wpf3D and returns the 2D chart's image, so only the messages tell that the picture is not the WPF chart's.</summary>
		public static string GetFallbackFailure(string name,int countBefore) {
			List<string> listMessages=ToothChartWrapper.GetFallbackMessagesSince(countBefore);
			if(listMessages.Count==0) {
				return null;
			}
			return name+": the WPF render failed and GetBitmap returned the Simple 2D fallback: "+string.Join("; ",listMessages);
		}

		///<summary>A forced render failure, for tests: holds the render thread in a job and sets ToothChartRenderer.MillisecondsTimeout to
		///millisecondsTimeout, so every render until Dispose times out and the wrapper's GetBitmap returns the Simple 2D chart's image. Make the
		///wrappers first (starting the engine renders a check image the first time in the process). scene is the holding job's scene.</summary>
		public static RenderThreadHold HoldRenderThread(ToothScene scene,int millisecondsTimeout) {
			return new RenderThreadHold(scene,millisecondsTimeout);
		}

		///<summary>The scene of a chart scene at a size and colour set, prepared through the relay on a 2D wrapper (the data is the same in every
		///engine), on an STA thread of its own.</summary>
		public static ToothScene BuildScene(string sceneName,ChartSize chartSize) {
			return StaRunner.Run(() => {
				using(ToothChartWrapper wrapper=new ToothChartWrapper()) {
					wrapper.Size=chartSize.Size;
					ChartScenes.Prepare(CreateRelay(wrapper),ChartScenes.Get(sceneName),chartSize.ColorSet);
					return ToothSceneBuilder.Build(wrapper.TcData);
				}
			});
		}

		///<summary>Prints a test's evidence line and keeps it in %TEMP%\ToothChartImageTests\&lt;fileName&gt; (as render-times-in-process.txt), because a
		///test runner shows a passing test's output only at a detailed verbosity. L-2's 150% run compares its determinism.txt with the 100% run's.</summary>
		public static void WriteEvidence(string fileName,string text) {
			Console.WriteLine(text);
			try {
				string folder=Path.Combine(Path.GetTempPath(),"ToothChartImageTests");
				Directory.CreateDirectory(folder);
				File.WriteAllText(Path.Combine(folder,fileName),text+"\r\n",new System.Text.UTF8Encoding(false));
			}
			catch(Exception ex) {
				Console.WriteLine("Not kept in a file: "+ex.Message);
			}
		}

		///<summary>Runs the shown wrapper's posted rebuild, which makes its live view (TC-3 fix round 3: never before the message loop runs) and shows the
		///scene in it, and returns the view once it shows a scene with the current data; null when no live view came within millisecondsTimeout.</summary>
		public static ToothChartWpfView WaitForLiveView(ToothChartWrapper wrapper,int millisecondsTimeout=20000) {
			WpfRendererTests.PumpUntil(() => wrapper.LiveViewWpf!=null && wrapper.LiveViewWpf.SceneShown!=null && !wrapper.IsWpfSceneDirty,millisecondsTimeout);
			ToothChartWpfView toothChartWpfView=wrapper.LiveViewWpf;
			if(toothChartWpfView==null || toothChartWpfView.SceneShown==null) {
				return null;
			}
			return toothChartWpfView;
		}

		///<summary>A borderless form off every screen but shown, for the tests that need a wrapper on screen (an interactive desktop session).</summary>
		public static System.Windows.Forms.Form CreateOffscreenForm(Size sizeClient) {
			System.Windows.Forms.Form form=new System.Windows.Forms.Form();
			form.FormBorderStyle=System.Windows.Forms.FormBorderStyle.None;
			form.ShowInTaskbar=false;
			form.StartPosition=System.Windows.Forms.FormStartPosition.Manual;
			form.Location=new Point(-32000,-32000);
			form.ClientSize=sizeClient;
			return form;
		}
	}

	///<summary>Holds the render thread inside the first job of one kind (ToothChartRenderer.JobCheck or JobRender) that starts after it is made, through
	///ToothChartRenderer.ActionJobStartForTests: WaitEntered says when the job is held, and Release lets it go on. Later jobs pass. Dispose removes
	///the hook and releases the job.</summary>
	public sealed class RenderJobHold:IDisposable {
		private readonly ManualResetEvent _manualResetEventEntered=new ManualResetEvent(false);
		private readonly ManualResetEvent _manualResetEventRelease=new ManualResetEvent(false);
		private int _isTaken;

		public RenderJobHold(string jobKind) {
			ToothChartRenderer.ActionJobStartForTests=kind => {
				if(kind!=jobKind || Interlocked.Exchange(ref _isTaken,1)==1) {
					return;
				}
				_manualResetEventEntered.Set();
				_manualResetEventRelease.WaitOne();
			};
		}

		public bool WaitEntered(int millisecondsTimeout) {
			return _manualResetEventEntered.WaitOne(millisecondsTimeout);
		}

		public void Release() {
			_manualResetEventRelease.Set();
		}

		public void Dispose() {
			ToothChartRenderer.ActionJobStartForTests=null;
			_manualResetEventRelease.Set();
		}
	}

	///<summary>The image host with its protected handle and paint calls opened for the tests.</summary>
	public class TestImageHost:ToothChartImageHost {
		public void DestroyHandleForTests() {
			DestroyHandle();
		}

		///<summary>Makes the handle again after DestroyHandleForTests.</summary>
		public void CreateHandleForTests() {
			if(!IsHandleCreated) {
				CreateHandle();
			}
		}

		///<summary>Paints the control into g as WM_PAINT would.</summary>
		public void PaintForTests(Graphics g) {
			OnPaint(new System.Windows.Forms.PaintEventArgs(g,ClientRectangle));
		}
	}

	///<summary>The wrapper with its protected handle calls opened for the tests.</summary>
	public class TestWrapper:ToothChartWrapper {
		public void DestroyHandleForTests() {
			DestroyHandle();
		}

		///<summary>Makes the handles of the wrapper and its engine control again after DestroyHandleForTests.</summary>
		public void CreateHandleForTests() {
			if(!IsHandleCreated) {
				CreateHandle();
			}
			foreach(System.Windows.Forms.Control control in Controls) {
				if(!control.IsHandleCreated) {
					control.CreateControl();
				}
				if(!control.IsHandleCreated) {
					IntPtr intPtrHandle=control.Handle;
				}
			}
		}
	}

	///<summary>See WpfCharts.HoldRenderThread. Dispose restores the timeout, frees the render thread and waits until the jobs queued in between
	///(the renders that timed out) have run.</summary>
	public sealed class RenderThreadHold:IDisposable {
		private readonly ManualResetEvent _manualResetEventRelease=new ManualResetEvent(false);
		private readonly int _millisecondsTimeoutOld;
		private bool _isDisposed;

		public RenderThreadHold(ToothScene scene,int millisecondsTimeout) {
			using(ManualResetEvent manualResetEventHeld=new ManualResetEvent(false)) {
				ToothChartRenderer.Instance.RenderAsync(scene,null,result => {
					manualResetEventHeld.Set();
					_manualResetEventRelease.WaitOne();
				});
				if(!manualResetEventHeld.WaitOne(ToothChartRenderer.MillisecondsTimeout)) {
					_manualResetEventRelease.Set();
					throw new TimeoutException("The render thread did not start the holding job.");
				}
			}
			_millisecondsTimeoutOld=ToothChartRenderer.MillisecondsTimeout;
			ToothChartRenderer.MillisecondsTimeout=millisecondsTimeout;
		}

		public void Dispose() {
			if(_isDisposed) {
				return;
			}
			_isDisposed=true;
			ToothChartRenderer.MillisecondsTimeout=_millisecondsTimeoutOld;
			_manualResetEventRelease.Set();
			ToothChartRenderer.Instance.WaitIdle();
			_manualResetEventRelease.Close();
		}
	}
}
