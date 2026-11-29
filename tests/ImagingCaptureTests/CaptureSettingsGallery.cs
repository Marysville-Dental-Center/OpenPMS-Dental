// The before/after gallery of the Capture settings window for package DEVSET (docs/specs/sensor-settings-per-device.md; docs/port-notes/DEVSET.md):
// the real window on a temporary capture.ini with a synthetic sensor driver's description, drawn off screen (a hidden HwndSource,
// RenderTargetBitmap) at 100% and 150% (144 DPI, as WPF draws the window on a 150% screen). Opt-in: OPMS_DEVSET_GALLERY names the folder;
// skipped otherwise. No device, database or program; fictional device and computer names only.
// Licensed under the GNU General Public License, version 2 or later. See LICENSE in the repository root.
using System;
using System.Collections.Generic;
using System.IO;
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
		///<summary>A fictional sensor driver's description: two settings that are the same on every computer and its USB instance ID.</summary>
		private const string SchemaJson="{\"schema\":\"source-settings-schema/1\",\"source\":\"Example Sensor DS\",\"version\":\"1.4\",\"settings\":["
			+"{\"key\":\"Sensor.XRaySource\",\"type\":\"choice\",\"values\":[\"Wall\",\"Handheld\"],\"default\":\"\",\"help\":\"The X-ray source the sensor waits for.\"},"
			+"{\"key\":\"Sensor.XRayMa\",\"type\":\"choice\",\"values\":[\"0.2\",\"0.5\",\"1\",\"2\",\"3\"],\"default\":\"\",\"help\":\"The generator's tube current.\"},"
			+"{\"key\":\"Capture.Timeout\",\"type\":\"integer\",\"min\":10,\"max\":600,\"default\":\"180\",\"help\":\"Seconds per arming.\"},"
			+"{\"key\":\"Sensor.UsbDevice\",\"type\":\"text\",\"default\":\"\",\"help\":\"The sensor's USB instance ID.\"}]}";
		private const string IniText="[Session]\r\nEnabled=1\r\n[Device.12]\r\nBits=16\r\nPolarity=AsDelivered\r\nSettingsCap=0x8101\r\nSettingsSchemaCap=0x8102\r\n"
			+"Source.Sensor.XRaySource=Wall\r\nSource.Sensor.XRayMa=2\r\nSource.Capture.Timeout=180\r\n"
			+"Source.Sensor.UsbDevice=USB\\VID_0000&PID_0001\\EXAMPLE0001\r\n";

		[TestMethod]
		public void Gallery_CaptureSettings_At100And150() {
			string folder=Environment.GetEnvironmentVariable("OPMS_DEVSET_GALLERY");
			if(string.IsNullOrEmpty(folder)) {
				Assert.Inconclusive("Opt-in: OPMS_DEVSET_GALLERY names the folder for the Capture settings pictures.");
			}
			Directory.CreateDirectory(folder);
			string tempDir=Path.Combine(Path.GetTempPath(),"CaptureSettingsGallery_"+Guid.NewGuid().ToString("N"));
			Directory.CreateDirectory(tempDir);
			Exception exception=null;
			Thread thread=new Thread(() => {
				try {
					if(!ControlPicturesWpf.RendersWpf()) {
						throw new AssertInconclusiveException("WPF draws nothing in this session (a disconnected or locked desktop): run the gallery on a "
							+"connected desktop.");
					}
					string pathIni=Path.Combine(tempDir,"capture.ini");
					File.WriteAllText(pathIni,IniText);
					File.WriteAllText(Path.Combine(tempDir,TwainSourceSettings.GetSchemaFileName(DeviceNum)),SchemaJson);
					foreach(float scale in new[] { 1f,1.5f }) {
						DrawState(Path.Combine(folder,"capture-settings-device-"+(int)Math.Round(scale*100)+".png"),pathIni,scale);
					}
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
			if(exception is AssertInconclusiveException) {
				throw exception;
			}
			if(exception!=null) {
				throw new AssertFailedException("The pictures were not made: "+exception,exception);
			}
		}

		///<summary>The window for device 12 with the USB instance ID row selected.</summary>
		private static void DrawState(string path,string pathIni,float scale) {
			CaptureSettingsServices services=new CaptureSettingsServices {
				Store=new FakeCaptureSettingsStore(),
				FuncLoadConfig=() => LocalCaptureConfig.Load(pathIni),
				FuncGetComputerName=() => "EXAMPLE-OP1",
				FuncNow=() => new DateTime(2026,11,29,9,0,0),
			};
			CaptureSettingsDevice device=new CaptureSettingsDevice { ImagingDeviceNum=DeviceNum,Description="Example intraoral sensor",
				TwainName="Example Sensor DS" };
			CaptureSettingsModel model=new CaptureSettingsModel(device,services);
			FrmCaptureSettings frm=new FrmCaptureSettings(model);
			Render(frm,path,scale,() => {
				int idx=model.IndexOf("Device","Source.Sensor.UsbDevice");
				Assert.IsTrue(idx>=0,"The driver's USB row.");
				frm.GetType().GetMethod("SelectRow",FlagsMember).Invoke(frm,new object[] { idx });
			});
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

		///<summary>Draws a Frm without a window (a hidden HwndSource, Measure, Arrange, RenderTargetBitmap at 96 DPI times scale), after raising its
		///Load as FrmODBase's WinForms frame raises it when the window opens, then actionAfterLoad.</summary>
		private static void Render(System.Windows.FrameworkElement frm,string path,float scale,Action actionAfterLoad) {
			double width=frm.Width;
			double height=frm.Height;
			System.Windows.Interop.HwndSourceParameters hwndSourceParameters=new System.Windows.Interop.HwndSourceParameters("GalleryFrm",
				(int)Math.Ceiling(width),(int)Math.Ceiling(height));
			hwndSourceParameters.WindowStyle=unchecked((int)0x80000000);//WS_POPUP without WS_VISIBLE: never shown
			System.Windows.Interop.HwndSource hwndSource=new System.Windows.Interop.HwndSource(hwndSourceParameters);
			try {
				hwndSource.RootVisual=frm;
				for(Type type=frm.GetType();type!=null;type=type.BaseType) {
					FieldInfo fieldInfo=type.GetField("Load",BindingFlags.Instance|BindingFlags.NonPublic|BindingFlags.DeclaredOnly);
					if(fieldInfo!=null) {
						((EventHandler)fieldInfo.GetValue(frm))?.Invoke(frm,EventArgs.Empty);
						break;
					}
				}
				actionAfterLoad();
				for(int i=0;i<3;i++) {
					frm.Measure(new System.Windows.Size(width,height));
					frm.Arrange(new System.Windows.Rect(0,0,width,height));
					frm.UpdateLayout();
					System.Windows.Threading.Dispatcher.CurrentDispatcher.Invoke(new Action(() => { }),System.Windows.Threading.DispatcherPriority.ContextIdle);
				}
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
