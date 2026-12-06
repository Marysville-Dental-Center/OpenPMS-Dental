// The before/after gallery of the Capture settings window for package DEVSET (docs/specs/sensor-settings-per-device.md; docs/port-notes/DEVSET.md):
// the real window on temporary capture.ini files with a synthetic sensor driver's description and a fake database of the device's shared
// settings, drawn off screen (a hidden HwndSource, RenderTargetBitmap) at 100% and 150% (144 DPI, as WPF draws the window on a 150% screen).
// Opt-in: OPMS_DEVSET_GALLERY names the folder; skipped otherwise, and inconclusive where WPF draws nothing (a disconnected desktop). The
// layout audit below runs everywhere: it lays the window out in each state without drawing it and checks that every control is inside the
// window, that no two overlap, and that no label's text is cut. No device, database or program; fictional device and computer names only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading;
using ImagingCapture.Settings;
using ImagingCapture.UI;
using ImagingDeviceManager.Capture;
using ImagingDeviceManager.Config;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ImagingCapture.Tests {
	[TestClass]
	public class CaptureSettingsGallery {
		private const BindingFlags FlagsMember=BindingFlags.Instance|BindingFlags.NonPublic|BindingFlags.Public;
		private const long DeviceNum=12;
		///<summary>A fictional sensor driver's description: settings that are the same on every computer and its USB instance ID.</summary>
		private const string SchemaJson="{\"schema\":\"source-settings-schema/1\",\"source\":\"Example Sensor DS\",\"version\":\"1.4\",\"settings\":["
			+"{\"key\":\"Sensor.XRaySource\",\"type\":\"choice\",\"values\":[\"Wall\",\"Handheld\"],\"default\":\"\",\"help\":\"The X-ray source the sensor waits for.\"},"
			+"{\"key\":\"Sensor.XRayMa\",\"type\":\"choice\",\"values\":[\"0.2\",\"0.5\",\"1\",\"2\",\"3\"],\"default\":\"\",\"help\":\"The generator's tube current.\"},"
			+"{\"key\":\"Capture.Timeout\",\"type\":\"integer\",\"min\":10,\"max\":600,\"default\":\"180\",\"help\":\"Seconds per arming.\"},"
			+"{\"key\":\"Sensor.UsbDevice\",\"type\":\"text\",\"default\":\"\",\"help\":\"The sensor's USB instance ID.\"}]}";
		private const string IniText="[Session]\r\nEnabled=1\r\n[Device.12]\r\nBits=16\r\nPolarity=AsDelivered\r\nSettingsCap=0x8101\r\nSettingsSchemaCap=0x8102\r\n"
			+"Source.Sensor.XRaySource=Wall\r\nSource.Sensor.XRayMa=2\r\nSource.Capture.Timeout=180\r\n"
			+"Source.Sensor.UsbDevice=USB\\VID_0000&PID_0001\\EXAMPLE0001\r\n";
		///<summary>Another computer's capture.ini: older values of the shared keys (leftovers), a driver setting the database has no tick for yet, and
		///no SettingsCap: every notice of a stored device at once.</summary>
		private const string IniTextOther="[Session]\r\nEnabled=1\r\n[Device.12]\r\nBits=8\r\nSource.Sensor.XRaySource=Handheld\r\nSource.Sensor.Gain=4\r\n"
			+"Source.Sensor.UsbDevice=USB\\VID_0000&PID_0001\\EXAMPLE0002\r\n";

		///<summary>The states drawn: the file name part, and how the window is set up.</summary>
		private static readonly string[] _arrayStates={ "device","device-stored-other-computer","device-changed-outside","device-display-image",
			"device-capability-hex","device-capability-names" };
		///<summary>IMG-CAPLABEL: the contract numbers of a fictional source, as [Device.12] lines.</summary>
		private const string IniCapabilities="ContinuousCap=0x8001\r\nSafeDisableCap=0x8002\r\nRefusedDisableCodes=0x8006|0x8007\r\nDisplayItem=0x8001\r\n";
		///<summary>IMG-CAPLABEL: the names such a source gives its condition codes and image information items in its settings description.</summary>
		private const string SchemaNames=",\"conditionCodes\":[{\"number\":32774,\"label\":\"Images pending\"},{\"number\":32775,\"label\":\"Closing\"}],"
			+"\"extImageInfo\":[{\"number\":32769,\"label\":\"Display image (8-bit)\"}]}";

		[TestMethod]
		public void Gallery_CaptureSettings_At100And150() {
			string folder=Environment.GetEnvironmentVariable("OPMS_DEVSET_GALLERY");
			if(string.IsNullOrEmpty(folder)) {
				Assert.Inconclusive("Opt-in: OPMS_DEVSET_GALLERY names the folder for the Capture settings pictures.");
			}
			Directory.CreateDirectory(folder);
			RunSta(tempDir => {
				if(!ControlPicturesWpf.RendersWpf()) {
					throw new AssertInconclusiveException("WPF draws nothing in this session (a disconnected or locked desktop): run the gallery on a "
						+"connected desktop.");
				}
				foreach(string state in _arrayStates) {
					foreach(float scale in new[] { 1f,1.5f }) {
						FrmCaptureSettings frm=CreateWindow(state,Path.Combine(tempDir,state+"-"+(int)Math.Round(scale*100)));
						Render(frm,Path.Combine(folder,"capture-settings-"+state+"-"+(int)Math.Round(scale*100)+".png"),scale);
					}
				}
			});
		}

		///<summary>The how-to picture docs/screenshots/howto-capture-settings-shared.png (docs/how-to/share-sensor-settings.md): a device not stored
		///yet, with the move notice and the Shared column, at 100%. Opt-in: OPMS_UI_DOC_SCREENSHOTS names the folder, as for the other how-to
		///pictures (docs/screenshots/README.md).</summary>
		[TestMethod]
		public void HowToScreenshot_CaptureSettingsShared() {
			string folder=Environment.GetEnvironmentVariable("OPMS_UI_DOC_SCREENSHOTS");
			if(string.IsNullOrEmpty(folder)) {
				Assert.Inconclusive("Opt-in: OPMS_UI_DOC_SCREENSHOTS names the folder for the how-to screenshots.");
			}
			Directory.CreateDirectory(folder);
			RunSta(tempDir => {
				if(!ControlPicturesWpf.RendersWpf()) {
					throw new AssertInconclusiveException("WPF draws nothing in this session (a disconnected or locked desktop): run it on a connected desktop.");
				}
				Render(CreateWindow("device",Path.Combine(tempDir,"howto")),Path.Combine(folder,"howto-capture-settings-shared.png"),1f);
			});
		}

		///<summary>The audit of the gallery's states without drawing (WPF lays out without a desktop): every control inside the window, no two
		///overlapping but the value box and list (one shows at a time), no label's text taller than the label, at the window's own size.</summary>
		[TestMethod]
		public void LayoutAudit_EveryState_ControlsInside_NoOverlap_NoTextCut() {
			List<string> listProblems=new List<string>();
			RunSta(tempDir => {
				foreach(string state in _arrayStates) {
					FrmCaptureSettings frm=CreateWindow(state,Path.Combine(tempDir,state));
					listProblems.AddRange(Audit(frm).Select(x => state+": "+x));
				}
			});
			//The findings also go to a file, since a runner may show only the first line of a message.
			File.WriteAllLines(Path.Combine(Path.GetTempPath(),"CaptureSettingsLayoutAudit.txt"),listProblems);
			if(listProblems.Count>0) {
				Assert.Fail(listProblems.Count+" layout problem(s): "+string.Join(" | ",listProblems));
			}
		}

		///<summary>Runs action on an STA thread with a temporary folder, rethrowing what it threw.</summary>
		private static void RunSta(Action<string> action) {
			string tempDir=Path.Combine(Path.GetTempPath(),"CaptureSettingsGallery_"+Guid.NewGuid().ToString("N"));
			Directory.CreateDirectory(tempDir);
			Exception exception=null;
			Thread thread=new Thread(() => {
				try {
					action(tempDir);
				}
				catch(Exception ex) {
					exception=ex;
				}
			});
			thread.SetApartmentState(ApartmentState.STA);
			thread.Start();
			thread.Join();
			try {
				Directory.Delete(tempDir,true);
			}
			catch(Exception) {
				//Only a temp folder.
			}
			if(exception is AssertInconclusiveException || exception is AssertFailedException) {
				throw exception;
			}
			if(exception!=null) {
				throw new AssertFailedException("The window could not be laid out: "+exception,exception);
			}
		}

		///<summary>The window for device 12 in a state, laid out (its Load raised) with the USB instance ID row selected:
		///device: not stored yet, this computer's file has the driver's settings (the move notice);
		///device-stored-other-computer: stored by another computer, seen on one with older values and no SettingsCap (leftovers);
		///device-changed-outside: stored, then a value changed in the database by hand (the repair).</summary>
		internal static FrmCaptureSettings CreateWindow(string state,string folder) {
			Directory.CreateDirectory(Path.Combine(folder,"A"));
			Directory.CreateDirectory(Path.Combine(folder,"B"));
			string pathA=Path.Combine(folder,"A","capture.ini");
			string pathB=Path.Combine(folder,"B","capture.ini");
			//IMG-DISP-2: the display image turned on (its item and the category for 16-bit originals), with the category row selected.
			bool isCapabilityState=state.StartsWith("device-capability",StringComparison.Ordinal);
			File.WriteAllText(pathA,state=="device-display-image" ? IniText+"DisplayItem=0x8001\r\nRawCategory=31\r\n"
				: isCapabilityState ? IniText+IniCapabilities : IniText);
			File.WriteAllText(pathB,IniTextOther);
			//IMG-CAPLABEL: device-capability-hex is a source that names nothing (before contract 1.6); device-capability-names one that does.
			bool isNamed=state=="device-capability-names";
			File.WriteAllText(Path.Combine(folder,"A",TwainSourceSettings.GetSchemaFileName(DeviceNum)),
				isNamed ? SchemaJson.Substring(0,SchemaJson.Length-1)+SchemaNames : SchemaJson);
			if(isNamed) {
				string jsonLabels=TwainCapabilityLabels.ToJson("Example Sensor DS","1.6",new List<TwainCapabilityLabel> {
					new TwainCapabilityLabel { Number=0x8001,Label="Continuous mode",Help="Keeps the sensor ready between slots; each image is offered as it is taken." },
					new TwainCapabilityLabel { Number=0x8002,Label="Safe disable",Help="The driver refuses to close while an image is on its way." },
					new TwainCapabilityLabel { Number=0x8101,Label="Driver settings",Help="" },
					new TwainCapabilityLabel { Number=0x8102,Label="Driver settings description",Help="" } });
				Assert.AreEqual("",TwainCapabilityLabels.Save(Path.Combine(folder,"A"),DeviceNum,jsonLabels));
			}
			File.WriteAllText(Path.Combine(folder,"B",TwainSourceSettings.GetSchemaFileName(DeviceNum)),SchemaJson);
			FakeCaptureSettingsStore store=new FakeCaptureSettingsStore();
			FakeDeviceSettingsStore deviceStore=new FakeDeviceSettingsStore { LogStore=store };
			string path=pathA;
			string computerName="EXAMPLE-OP1";
			if(state!="device") {
				CaptureSettingsModel modelMove=Model(store,deviceStore,pathA,computerName);
				CaptureSettingsSaveResult result=modelMove.Save();
				Assert.IsTrue(result.IsDeviceSaved,result.Error);
			}
			if(state=="device-stored-other-computer") {
				path=pathB;
				computerName="EXAMPLE-OP2";
			}
			if(state=="device-changed-outside") {
				deviceStore.SetRow(DeviceNum,"Source.Sensor.XRaySource","Handheld");
			}
			CaptureSettingsServices services=Services(store,deviceStore,path,computerName);
			services.CategoryRule=new ImageCategoryRule(() => new List<ImageCategoryItem> { new ImageCategoryItem(20,"X-Rays","X",false),
				new ImageCategoryItem(31,"X-ray originals","",false) });
			services.FuncGetMountTemplates=() => new List<MountTemplateCategory>();
			services.FuncCreateImageCategory=name => 41;
			CaptureSettingsModel model=new CaptureSettingsModel(Device(),services);
			FrmCaptureSettings frm=new FrmCaptureSettings(model);
			//As in the program, the Frm is laid out at its size before its Load (FrmODBase raises Load after the Frm's Loaded): the grid's dynamic
			//Note column takes the width left when Load fills the grid, and an unmeasured grid (ActualWidth 0) would leave it at its 20 px minimum.
			LayOut(frm);
			RaiseLoad(frm);
			int idx=model.IndexOf("Device",state=="device-display-image" ? "RawCategory" : isCapabilityState ? "ContinuousCap" : "Source.Sensor.UsbDevice");
			Assert.IsTrue(idx>=0,"The row to select.");
			frm.GetType().GetMethod("SelectRow",FlagsMember).Invoke(frm,new object[] { idx });
			if(state=="device-display-image" || isCapabilityState) {
				//The selected row in view, with the rows above it, as after a click on it.
				WpfControls.UI.Grid grid=(WpfControls.UI.Grid)frm.FindName("gridSettings");
				LayOut(frm);
				grid.SetSelected(idx);
				grid.ScrollValue=Math.Max(0,grid.ListGridRows[idx].State.YPos-200);
			}
			//The file line shows the program's own path, not this run's temporary folder (which names the Windows user).
			((WpfControls.UI.Label)frm.FindName("labelFile")).Text="capture.ini: "+Path.Combine(@"C:\ProgramData",LocalCaptureConfig.FolderRelative,
				LocalCaptureConfig.FileName)+".";
			return frm;
		}

		private static CaptureSettingsDevice Device() {
			return new CaptureSettingsDevice { ImagingDeviceNum=DeviceNum,Description="Example intraoral sensor",TwainName="Example Sensor DS" };
		}

		private static CaptureSettingsServices Services(FakeCaptureSettingsStore store,FakeDeviceSettingsStore deviceStore,string pathIni,string computerName) {
			return new CaptureSettingsServices {
				Store=store,
				FuncLoadConfig=() => LocalCaptureConfig.Load(pathIni),
				FuncGetComputerName=() => computerName,
				FuncNow=() => new DateTime(2026,11,29,9,0,0),
				DeviceSettingsStore=deviceStore,
			};
		}

		private static CaptureSettingsModel Model(FakeCaptureSettingsStore store,FakeDeviceSettingsStore deviceStore,string pathIni,string computerName) {
			CaptureSettingsModel model=new CaptureSettingsModel(Device(),Services(store,deviceStore,pathIni,computerName));
			model.Load();
			return model;
		}

		///<summary>Raises the Frm's Load as FrmODBase's WinForms frame raises it when the window opens.</summary>
		private static void RaiseLoad(System.Windows.FrameworkElement frm) {
			for(Type type=frm.GetType();type!=null;type=type.BaseType) {
				FieldInfo fieldInfo=type.GetField("Load",BindingFlags.Instance|BindingFlags.NonPublic|BindingFlags.DeclaredOnly);
				if(fieldInfo!=null) {
					((EventHandler)fieldInfo.GetValue(frm))?.Invoke(frm,EventArgs.Empty);
					return;
				}
			}
		}

		private static void LayOut(System.Windows.FrameworkElement frm) {
			for(int i=0;i<3;i++) {
				frm.Measure(new System.Windows.Size(frm.Width,frm.Height));
				frm.Arrange(new System.Windows.Rect(0,0,frm.Width,frm.Height));
				frm.UpdateLayout();
			}
		}

		///<summary>The audit's findings for the laid-out window, one sentence each.</summary>
		private static List<string> Audit(FrmCaptureSettings frm) {
			LayOut(frm);
			List<string> listProblems=new List<string>();
			System.Windows.Controls.Panel panel=(System.Windows.Controls.Panel)frm.Content;
			List<System.Windows.FrameworkElement> listElements=panel.Children.OfType<System.Windows.FrameworkElement>()
				.Where(x => x.Visibility==System.Windows.Visibility.Visible && x.Name!="").ToList();
			Dictionary<string,System.Windows.Rect> dictRects=new Dictionary<string,System.Windows.Rect>();
			foreach(System.Windows.FrameworkElement element in listElements) {
				System.Windows.Point point=element.TranslatePoint(new System.Windows.Point(0,0),panel);
				System.Windows.Rect rect=new System.Windows.Rect(point,new System.Windows.Size(element.ActualWidth,element.ActualHeight));
				dictRects[element.Name]=rect;
				if(rect.Left<0 || rect.Top<0 || rect.Right>frm.Width+0.5 || rect.Bottom>frm.Height+0.5) {
					listProblems.Add(element.Name+" is outside the window ("+rect+").");
				}
			}
			//The grid's columns fill it: the last (Note, width dynamic) ends at the grid's right edge, less its border and the vertical scroll bar,
			//and every column is at least as wide as its header's text.
			WpfControls.UI.Grid grid=(WpfControls.UI.Grid)frm.FindName("gridSettings");
			if(grid.Columns.Count>0) {
				int rightLast=grid.Columns[grid.Columns.Count-1].State.Right;
				if(rightLast<grid.ActualWidth-2-System.Windows.SystemParameters.VerticalScrollBarWidth-4) {
					listProblems.Add("gridSettings' columns end at "+rightLast+" of "+grid.ActualWidth+": the dynamic Note column does not fill the grid.");
				}
				foreach(WpfControls.UI.GridColumn gridColumn in grid.Columns) {
					System.Windows.Controls.TextBlock textBlockHeader=new System.Windows.Controls.TextBlock { Text=gridColumn.Heading,
						FontWeight=System.Windows.FontWeights.Bold };
					textBlockHeader.Measure(new System.Windows.Size(double.PositiveInfinity,double.PositiveInfinity));
					if(gridColumn.State.Width<textBlockHeader.DesiredSize.Width) {
						listProblems.Add("gridSettings' column "+gridColumn.Heading+" is "+gridColumn.State.Width+" wide, narrower than its header.");
					}
				}
			}
			List<string> listNames=dictRects.Keys.ToList();
			for(int i=0;i<listNames.Count;i++) {
				for(int j=i+1;j<listNames.Count;j++) {
					bool isEditorPair=new[] { listNames[i],listNames[j] }.OrderBy(x => x).SequenceEqual(new[] { "comboValue","textValue" });
					System.Windows.Rect rectIntersect=System.Windows.Rect.Intersect(dictRects[listNames[i]],dictRects[listNames[j]]);
					if(!isEditorPair && !rectIntersect.IsEmpty && rectIntersect.Width>0.5 && rectIntersect.Height>0.5) {
						listProblems.Add(listNames[i]+" overlaps "+listNames[j]+".");
					}
				}
			}
			//The texts of labels, check boxes and buttons (a grid cell may cut its text: the grid shows the whole value below it).
			foreach(System.Windows.FrameworkElement element in listElements.Where(x => x is WpfControls.UI.Label || x is WpfControls.UI.CheckBox
				|| x is WpfControls.UI.Button))
			{
				foreach(System.Windows.Controls.TextBlock textBlock in Descendants(element).OfType<System.Windows.Controls.TextBlock>()) {
					if(string.IsNullOrEmpty(textBlock.Text)) {
						continue;
					}
					double widthAvailable=Math.Max(1,element.ActualWidth-textBlock.Margin.Left-textBlock.Margin.Right-textBlock.Padding.Left
						-textBlock.Padding.Right);
					System.Windows.Controls.TextBlock textBlockMeasured=new System.Windows.Controls.TextBlock {
						Text=textBlock.Text,
						FontFamily=textBlock.FontFamily,
						FontSize=textBlock.FontSize,
						FontWeight=textBlock.FontWeight,
						TextWrapping=textBlock.TextWrapping,
					};
					textBlockMeasured.Measure(new System.Windows.Size(textBlock.TextWrapping==System.Windows.TextWrapping.NoWrap ? double.PositiveInfinity
						: widthAvailable,double.PositiveInfinity));
					System.Windows.Size sizeNeeded=textBlockMeasured.DesiredSize;
					if(sizeNeeded.Height>element.ActualHeight+0.5 || (textBlock.TextWrapping==System.Windows.TextWrapping.NoWrap
						&& sizeNeeded.Width>widthAvailable+0.5))
					{
						listProblems.Add(element.Name+" cuts its text ("+Math.Ceiling(sizeNeeded.Width)+" x "+Math.Ceiling(sizeNeeded.Height)+" needed, "
							+element.ActualWidth+" x "+element.ActualHeight+" there): "+textBlock.Text);
					}
				}
			}
			return listProblems;
		}

		private static IEnumerable<System.Windows.DependencyObject> Descendants(System.Windows.DependencyObject parent) {
			int count=System.Windows.Media.VisualTreeHelper.GetChildrenCount(parent);
			for(int i=0;i<count;i++) {
				System.Windows.DependencyObject child=System.Windows.Media.VisualTreeHelper.GetChild(parent,i);
				yield return child;
				foreach(System.Windows.DependencyObject descendant in Descendants(child)) {
					yield return descendant;
				}
			}
		}

		///<summary>Whether WPF draws in this session (UiRefreshTests' ControlPictures.RendersWpf): a filled square in a RenderTargetBitmap.</summary>
		private static class ControlPicturesWpf {
			public static bool RendersWpf() {
				System.Windows.Media.DrawingVisual drawingVisual=new System.Windows.Media.DrawingVisual();
				using(System.Windows.Media.DrawingContext drawingContext=drawingVisual.RenderOpen()) {
					drawingContext.DrawRectangle(System.Windows.Media.Brushes.Black,null,new System.Windows.Rect(2,2,12,12));
				}
				System.Windows.Media.Imaging.RenderTargetBitmap renderTargetBitmap=new System.Windows.Media.Imaging.RenderTargetBitmap(16,16,96,96,
					System.Windows.Media.PixelFormats.Pbgra32);
				renderTargetBitmap.Render(drawingVisual);
				byte[] arrayPixels=new byte[16*16*4];
				renderTargetBitmap.CopyPixels(arrayPixels,16*4,0);
				return arrayPixels[(8*16+8)*4+3]>=128;
			}
		}

		///<summary>Draws a laid-out Frm without showing a window (a hidden HwndSource, RenderTargetBitmap at 96 DPI times scale).</summary>
		private static void Render(System.Windows.FrameworkElement frm,string path,float scale) {
			double width=frm.Width;
			double height=frm.Height;
			System.Windows.Interop.HwndSourceParameters hwndSourceParameters=new System.Windows.Interop.HwndSourceParameters("GalleryFrm",
				(int)Math.Ceiling(width),(int)Math.Ceiling(height));
			hwndSourceParameters.WindowStyle=unchecked((int)0x80000000);//WS_POPUP without WS_VISIBLE: never shown
			System.Windows.Interop.HwndSource hwndSource=new System.Windows.Interop.HwndSource(hwndSourceParameters);
			try {
				hwndSource.RootVisual=frm;
				LayOut(frm);
				System.Windows.Threading.Dispatcher.CurrentDispatcher.Invoke(new Action(() => { }),System.Windows.Threading.DispatcherPriority.ContextIdle);
				int pixelWidth=(int)Math.Ceiling(width*scale);
				int pixelHeight=(int)Math.Ceiling(height*scale);
				System.Windows.Media.Imaging.RenderTargetBitmap renderTargetBitmap=new System.Windows.Media.Imaging.RenderTargetBitmap(pixelWidth,pixelHeight,
					96*scale,96*scale,System.Windows.Media.PixelFormats.Pbgra32);
				System.Windows.Media.DrawingVisual drawingVisual=new System.Windows.Media.DrawingVisual();
				using(System.Windows.Media.DrawingContext drawingContext=drawingVisual.RenderOpen()) {
					drawingContext.DrawRectangle(System.Windows.Media.Brushes.White,null,new System.Windows.Rect(0,0,width,height));
				}
				renderTargetBitmap.Render(drawingVisual);
				renderTargetBitmap.Render(frm);
				System.Windows.Media.Imaging.PngBitmapEncoder pngBitmapEncoder=new System.Windows.Media.Imaging.PngBitmapEncoder();
				pngBitmapEncoder.Frames.Add(System.Windows.Media.Imaging.BitmapFrame.Create(renderTargetBitmap));
				using(FileStream fileStream=File.Create(path)) {
					pngBitmapEncoder.Save(fileStream);
				}
			}
			finally {
				hwndSource.RootVisual=null;
				hwndSource.Dispose();
			}
		}
	}
}
