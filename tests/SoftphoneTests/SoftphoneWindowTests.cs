// The softphone's windows (docs/specs/crm.md, section 4.1.5): a layout audit of each state at 100% and 150% without drawing (every control
// inside the client area, no two overlapping, no label's text cut), the gallery at 100% and 150% (opt-in: OPMS_SOFTPHONE_GALLERY names the
// folder) and the how-to pictures (opt-in: OPMS_UI_DOC_SCREENSHOTS). The windows run on a fake library (EngineTests' FakeSipLibrary):
// no phone system, no sound device; a fictional server and 555-01xx numbers. And the panel state, without a window.
// Licensed under the GNU General Public License, version 2 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading;
using System.Windows.Forms;
using CodeBase;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDental;

namespace OpenPmsDentalBusiness.Softphone.Tests {
	[TestClass]
	public class SoftphoneWindowTests {
		private const BindingFlags FlagsMember=BindingFlags.Instance|BindingFlags.NonPublic|BindingFlags.Public;
		///<summary>The states drawn: the file name part.</summary>
		private static readonly string[] _arrayStates={ "settings-new","settings-saved","softphone-registered","softphone-connected","softphone-off","incoming",
			//CRM-3c: the dial prefix from the OpenPMS API (and without it), the extension to send, a click to call while a call is up.
			"settings-prefix","settings-noapi","settings-norecord","softphone-extension","softphone-busy" };

		[TestMethod]
		public void PanelState_FollowsTheCall() {
			DateTime now=new DateTime(2026,11,29,10,0,0,DateTimeKind.Utc);
			SoftphoneRegistration registered=new SoftphoneRegistration(SoftphoneRegistrationState.Registered,200,"OK");
			SoftphonePanelState idle=SoftphonePanelState.Compute(true,registered,new List<SoftphoneCall>(),"555-0123",false,now);
			Assert.IsTrue(idle.CanCall);
			Assert.IsFalse(idle.CanHangup || idle.CanAnswer || idle.CanHold || idle.CanMute);
			Assert.AreEqual("Registered",idle.RegistrationText);
			Assert.AreEqual("No call",idle.CallText);
			Assert.IsFalse(SoftphonePanelState.Compute(true,registered,new List<SoftphoneCall>(),"call me",false,now).CanCall,"nothing to dial");
			Assert.IsFalse(SoftphonePanelState.Compute(false,SoftphoneRegistration.Off,new List<SoftphoneCall>(),"5550123",false,now).CanCall,"off");
			SoftphoneCall ringing=new SoftphoneCall(1,SoftphoneCallDirection.Incoming,SoftphoneCallStatus.RingingHere,"5550142","Jane Example",false,180,"",0,now,
				DateTime.MinValue,DateTime.MinValue);
			SoftphonePanelState stateRinging=SoftphonePanelState.Compute(true,registered,new List<SoftphoneCall> { ringing },"",false,now);
			Assert.IsTrue(stateRinging.CanAnswer);
			Assert.IsTrue(stateRinging.CanHangup);
			Assert.IsFalse(stateRinging.CanHold);
			StringAssert.StartsWith(stateRinging.CallText,"Jane Example (5550142): Incoming call");
			SoftphoneCall connected=new SoftphoneCall(2,SoftphoneCallDirection.Outgoing,SoftphoneCallStatus.Connected,"5550123","",true,200,"OK",0,now,
				now.AddSeconds(-65),DateTime.MinValue);
			SoftphonePanelState stateConnected=SoftphonePanelState.Compute(true,registered,new List<SoftphoneCall> { connected },"5550188",true,now);
			Assert.IsTrue(stateConnected.CanHold && stateConnected.CanMute && stateConnected.CanTransfer && stateConnected.IsDialPadTones);
			Assert.IsFalse(stateConnected.CanCall,"one connected call at a time");
			Assert.AreEqual("Unmute",stateConnected.MuteText);
			Assert.AreEqual("5550123: Connected (encrypted) 1:05",stateConnected.CallText);
			SoftphoneCall held=new SoftphoneCall(2,SoftphoneCallDirection.Outgoing,SoftphoneCallStatus.OnHold,"5550123","",true,200,"OK",0,now,now,DateTime.MinValue);
			SoftphonePanelState stateHeld=SoftphonePanelState.Compute(true,registered,new List<SoftphoneCall> { held },"",false,now);
			Assert.AreEqual("Resume",stateHeld.HoldText);
			Assert.IsFalse(stateHeld.IsDialPadTones);
		}

		[TestMethod]
		public void LayoutAudit_EveryState_100And150_ControlsInside_NoOverlap_NoTextCut() {
			List<string> listProblems=new List<string>();
			RunSta(folder => {
				foreach(string state in _arrayStates) {
					foreach(float scale in new[] { 1f,1.5f }) {
						using WindowState windowState=WindowState.Create(state,folder);
						LayOutAt(windowState.Form,scale);
						listProblems.AddRange(Audit(windowState.Form).Select(x => state+" at "+(int)Math.Round(scale*100)+"%: "+x));
					}
				}
			});
			File.WriteAllLines(Path.Combine(Path.GetTempPath(),"SoftphoneLayoutAudit.txt"),listProblems);
			if(listProblems.Count>0) {
				Assert.Fail(listProblems.Count+" layout problem(s): "+string.Join(" | ",listProblems));
			}
		}

		[TestMethod]
		public void Gallery_SoftphoneWindows_At100And150() {
			string? folderOut=Environment.GetEnvironmentVariable("OPMS_SOFTPHONE_GALLERY");
			if(string.IsNullOrEmpty(folderOut)) {
				Assert.Inconclusive("Opt-in: OPMS_SOFTPHONE_GALLERY names the folder for the softphone's pictures.");
			}
			Directory.CreateDirectory(folderOut);
			RunSta(folder => {
				foreach(string state in _arrayStates) {
					foreach(float scale in new[] { 1f,1.5f }) {
						using WindowState windowState=WindowState.Create(state,folder);
						Render(windowState.Form,scale,Path.Combine(folderOut,"softphone-"+state+"-"+(int)Math.Round(scale*100)+".png"));
					}
				}
			});
		}

		///<summary>The how-to pictures docs/screenshots/howto-softphone-settings.png and howto-softphone.png (docs/how-to/turn-on-the-softphone.md),
		///at 100%. Opt-in: OPMS_UI_DOC_SCREENSHOTS names the folder, as for the other how-to pictures (docs/screenshots/README.md).</summary>
		[TestMethod]
		public void HowToScreenshots_Softphone() {
			string? folderOut=Environment.GetEnvironmentVariable("OPMS_UI_DOC_SCREENSHOTS");
			if(string.IsNullOrEmpty(folderOut)) {
				Assert.Inconclusive("Opt-in: OPMS_UI_DOC_SCREENSHOTS names the folder for the how-to screenshots.");
			}
			Directory.CreateDirectory(folderOut);
			RunSta(folder => {
				foreach((string state,string file) in new[] { ("settings-saved","howto-softphone-settings.png"),("softphone-connected","howto-softphone.png"),
					("incoming","howto-softphone-incoming.png") })
				{
					using WindowState windowState=WindowState.Create(state,folder);
					Render(windowState.Form,1f,Path.Combine(folderOut,file));
				}
			});
		}

		#region Helpers
		///<summary>A window in one state, with the service and engine behind it, stopped and disposed together.</summary>
		private sealed class WindowState:IDisposable {
			public FormODBase Form=null!;
			private SoftphoneService? _softphoneService;

			public static WindowState Create(string state,string folder) {
				WindowState windowState=new WindowState();
				string folderState=Path.Combine(folder,state+"-"+Guid.NewGuid().ToString("N"));
				Directory.CreateDirectory(folderState);
				string pathLibrary=Path.Combine(folderState,"opms_sip.dll");
				File.WriteAllBytes(pathLibrary,new byte[] { 0 });//only its existence is looked at: the fake is the library
				FakeSipLibrary fake=new FakeSipLibrary();
				SoftphoneService service=new SoftphoneService(SoftphoneSettingsFile.GetPath(folderState),Path.Combine(folderState,SoftphoneAudioSettings.FileName),
					() => pathLibrary,x => fake,null);
				//CRM-3c: the dial prefix is the OpenPMS API's (a fake store here); settings-noapi: this computer does not use the API.
				service.DialPrefixStore=state=="settings-noapi" ? (ISoftphoneDialPrefixStore)new NoSoftphoneDialPrefixStore()
					: state=="settings-norecord" ? new ClickToCallDialerTests.FakePrefixStore { Prefix=new SoftphoneDialPrefix(SoftphoneDialPrefixState.NoRecord,
						problem:OpenPmsDentalBusiness.Api.Comm.ApiSoftphoneDialPrefixStore.ProblemNoRecord) }
					: new ClickToCallDialerTests.FakePrefixStore { Prefix=new SoftphoneDialPrefix(SoftphoneDialPrefixState.Read,state=="settings-prefix" ? "9" : "","\"e1\"") };
				windowState._softphoneService=service;
				if(state!="settings-new") {
					SoftphoneSettings settings=new SoftphoneSettings { IsEnabled=state!="softphone-off",Server="pbx.example.com",Port=5061,Transport=SipTransportKind.Tls,
						UserName="frontdesk01" };
					settings.SetPassword("Example-Sip-Secret-0123");
					SoftphoneSettingsFile.Write(service.SettingsPath,settings);
				}
				service.LoadSettings();
				if(state.StartsWith("softphone",StringComparison.Ordinal) && state!="softphone-off" || state=="incoming") {
					service.StartAsync().GetAwaiter().GetResult();
					service.Engine!.WaitForRegistrationAsync(TimeSpan.FromSeconds(10)).GetAwaiter().GetResult();
				}
				if(state=="softphone-connected" || state=="softphone-extension" || state=="softphone-busy") {
					service.DialAsync("555-0123").GetAwaiter().GetResult();
					WaitUntil(() => service.Engine!.Calls.Any(x => x.Status==SoftphoneCallStatus.Connected));
				}
				SoftphoneCall? incoming=null;
				if(state=="incoming") {
					service.Engine!.IncomingCall+=(sender,e) => incoming=e.Call;
					fake.Push(new SipEvent(SipEventKind.IncomingCall,3,0,0,0,"\"Jane Example\" <sip:5550142@pbx.example.com>"));
					WaitUntil(() => incoming!=null);
				}
				switch(state) {
					case "settings-new":
					case "settings-saved":
					case "settings-prefix":
					case "settings-noapi":
					case "settings-norecord":
						FormSoftphoneSettings formSoftphoneSettings=new FormSoftphoneSettings(service);
						formSoftphoneSettings.FuncCanEditDialPrefix=() => state!="settings-new";//settings-new: a user without Setup or Phone Extension
						formSoftphoneSettings.ReadDialPrefixAsync().GetAwaiter().GetResult();
						windowState.Form=formSoftphoneSettings;
						break;
					case "incoming":
						windowState.Form=new FormSoftphoneIncoming(service,incoming!);
						break;
					default:
						FormSoftphone formSoftphone=new FormSoftphone(service);
						if(state=="softphone-registered") {
							formSoftphone.SetNumber("(555) 555-0188");
						}
						if(state=="softphone-extension") {
							formSoftphone.ShowExtension("45");
						}
						if(state=="softphone-busy") {
							formSoftphone.ShowNumberWhileBusy("(555)555-0147");
						}
						windowState.Form=formSoftphone;
						break;
				}
				return windowState;
			}

			private static void WaitUntil(Func<bool> condition) {
				DateTime deadline=DateTime.UtcNow.AddSeconds(10);
				while(!condition()) {
					if(DateTime.UtcNow>deadline) {
						throw new TimeoutException("The softphone did not reach the state.");
					}
					Thread.Sleep(10);
				}
			}

			public void Dispose() {
				Form?.Dispose();
				_softphoneService?.StopAsync().Wait(TimeSpan.FromSeconds(10));
			}
		}

		///<summary>Lays the window out at scale as a screen at that scale would (LayoutManager), its client panel at its whole scaled size.</summary>
		private static void LayOutAt(FormODBase form,float scale) {
			LayoutManagerForms layoutManager=(LayoutManagerForms)typeof(FormODBase).GetField("LayoutManager",FlagsMember)!.GetValue(form)!;
			if(form.PanelClient==null) {
				layoutManager.SetPanelClient(form);
			}
			layoutManager.SetScaleMS(scale);
			int widthBorder=(int)Math.Round(8+(5*(layoutManager.GetScaleMS()-1)),MidpointRounding.AwayFromZero);
			int width=layoutManager.Scale(layoutManager.SizeClientOriginal.Width)+widthBorder*2;
			int height=layoutManager.Scale(layoutManager.SizeClientOriginal.Height)+widthBorder+layoutManager.GetHeightTitleBar();
			form.Bounds=new Rectangle(form.Left,form.Top,width,height);
			layoutManager.LayoutFormBoundsAndFonts(form);
			Size sizeClient=new Size(layoutManager.Scale(layoutManager.SizeClientOriginal.Width),layoutManager.Scale(layoutManager.SizeClientOriginal.Height));
			Control? panelClient=form.PanelClient;
			if(panelClient!=null && (panelClient.Width<sizeClient.Width || panelClient.Height<sizeClient.Height)) {
				panelClient.Size=new Size(Math.Max(panelClient.Width,sizeClient.Width),Math.Max(panelClient.Height,sizeClient.Height));
				layoutManager.LayoutControlBoundsAndFonts(panelClient);
			}
			if(scale!=1f) {
				ScaleFontsAsWindowsDoes(panelClient??form,scale);
			}
		}

		///<summary>As the UI galleries do (tests/UiRefreshTests/GridStyleGallery.cs, ScaleFontsAsWindowsDoes): on a 150% screen Windows draws the
		///labels', buttons' and check boxes' text at its dpi, which LayoutManager leaves to it; off screen at 96 dpi their fonts are scaled here.
		///Every size is read before any is set.</summary>
		private static void ScaleFontsAsWindowsDoes(Control control,float scale) {
			List<Tuple<Control,Font>> listScaled=new List<Tuple<Control,Font>>();
			CollectFonts(control,listScaled);
			foreach(Tuple<Control,Font> tuple in listScaled) {
				tuple.Item1.Font=new Font(tuple.Item2.FontFamily,tuple.Item2.Size*scale,tuple.Item2.Style);
			}
		}

		private static void CollectFonts(Control control,List<Tuple<Control,Font>> listScaled) {
			foreach(Control child in control.Controls) {
				if(child is Label || child is ButtonBase || child is OpenPmsDental.UI.CheckBox) {
					listScaled.Add(Tuple.Create(child,child.Font));
					continue;
				}
				//The program's combo box draws its text with its font, which LayoutManager scales on a 150% screen; off screen, once the window has
				//been shown at 96 dpi, it keeps the 100% size: it is given the body font at the scale.
				if(child is OpenPmsDental.UI.ComboBox && child.Font.Size<UiTheme.FontBody.Size*1.2f) {
					listScaled.Add(Tuple.Create(child,UiTheme.FontBody));
					continue;
				}
				CollectFonts(child,listScaled);
			}
		}

		///<summary>Every control inside the client area, no two visible controls overlapping, no label's text wider or taller than the label.</summary>
		private static List<string> Audit(FormODBase form) {
			List<string> listProblems=new List<string>();
			Control root=form.PanelClient??(Control)form;
			List<Control> listControls=root.Controls.Cast<Control>().Where(x => x.Visible || !x.IsHandleCreated).ToList();
			foreach(Control control in listControls) {
				if(control.Left<0 || control.Top<0 || control.Right>root.ClientSize.Width || control.Bottom>root.ClientSize.Height) {
					listProblems.Add(control.Name+" is outside the window ("+control.Bounds+" in "+root.ClientSize+")");
				}
				if(control is Label label && label.Text!="") {
					Size sizeText=TextRenderer.MeasureText(label.Text,label.Font,new Size(label.Width,int.MaxValue),TextFormatFlags.WordBreak|TextFormatFlags.TextBoxControl);
					if(sizeText.Height>label.Height+1) {
						listProblems.Add(control.Name+"'s text is cut ("+sizeText.Height+" px for "+label.Height+" px): "+label.Text);
					}
				}
				if(control is OpenPmsDental.UI.ComboBox comboBox) {
					//Every choice fits beside the drop-down arrow (about a field height wide).
					for(int i=0;i<comboBox.Items.Count;i++) {
						string text=comboBox.Items.GetTextShowingAt(i);
						int widthText=TextRenderer.MeasureText(text,comboBox.Font).Width;
						if(widthText>comboBox.Width-comboBox.Height-4) {
							listProblems.Add(control.Name+"'s choice is cut ("+widthText+" px for "+(comboBox.Width-comboBox.Height-4)+" px): "+text);
						}
					}
				}
				if(control is System.Windows.Forms.Button || control is OpenPmsDental.UI.Button) {
					Size sizeText=TextRenderer.MeasureText(control.Text,control.Font);
					if(sizeText.Width>control.Width-4) {
						listProblems.Add(control.Name+"'s text does not fit ("+sizeText.Width+" px for "+control.Width+" px): "+control.Text);
					}
				}
			}
			for(int i=0;i<listControls.Count;i++) {
				for(int j=i+1;j<listControls.Count;j++) {
					if(listControls[i].Bounds.IntersectsWith(listControls[j].Bounds)) {
						listProblems.Add(listControls[i].Name+" overlaps "+listControls[j].Name);
					}
				}
			}
			return listProblems;
		}

		[System.Runtime.InteropServices.DllImport("user32.dll")]
		private static extern bool PrintWindow(IntPtr hwnd,IntPtr hdc,uint flags);
		private const uint PW_RENDERFULLCONTENT=2;

		///<summary>Shows the window off screen (a connected desktop draws it), lays it out at scale and saves its client area as Windows drew it
		///(PrintWindow). A window that comes out one colour (a disconnected or locked desktop) is reported, not saved as a picture.</summary>
		private static void Render(FormODBase form,float scale,string path) {
			form.StartPosition=FormStartPosition.Manual;
			form.Location=new Point(-20000,-20000);
			form.ShowInTaskbar=false;
			form.Show();
			Application.DoEvents();
			LayOutAt(form,scale);
			using Bitmap bitmapWindow=new Bitmap(form.Width,form.Height,PixelFormat.Format24bppRgb);
			//Windows may not have painted the window yet: a few tries, each after the messages are handled.
			for(int attempt=0;attempt<10;attempt++) {
				form.Refresh();
				Application.DoEvents();
				Thread.Sleep(50);
				Application.DoEvents();
				using(Graphics g=Graphics.FromImage(bitmapWindow)) {
					IntPtr hdc=g.GetHdc();
					try {
						PrintWindow(form.Handle,hdc,PW_RENDERFULLCONTENT);
					}
					finally {
						g.ReleaseHdc(hdc);
					}
				}
				if(!IsOneColour(bitmapWindow)) {
					break;
				}
			}
			Control root=form.PanelClient??(Control)form;
			Point pointRoot=root.PointToScreen(Point.Empty);
			int xOffset=pointRoot.X-form.Bounds.X;
			int yOffset=pointRoot.Y-form.Bounds.Y;
			Rectangle rectangleCrop=Rectangle.Intersect(new Rectangle(xOffset,yOffset,root.Width,root.Height),new Rectangle(0,0,bitmapWindow.Width,bitmapWindow.Height));
			using Bitmap bitmap=bitmapWindow.Clone(rectangleCrop,PixelFormat.Format24bppRgb);
			if(IsOneColour(bitmap)) {
				//CRM-3c: a locked desktop prints nothing: the window draws itself (WM_PRINT, as DrawToBitmap does), children included.
				using Bitmap bitmapDrawn=new Bitmap(root.Width,root.Height,PixelFormat.Format24bppRgb);
				root.DrawToBitmap(bitmapDrawn,new Rectangle(0,0,root.Width,root.Height));
				form.Hide();
				if(!IsOneColour(bitmapDrawn)) {
					bitmapDrawn.Save(path,ImageFormat.Png);
					return;
				}
			}
			form.Hide();
			if(IsOneColour(bitmap)) {
				throw new AssertInconclusiveException("Windows drew the window as one colour (a disconnected or locked desktop): run the gallery on a connected desktop.");
			}
			bitmap.Save(path,ImageFormat.Png);
		}

		private static bool IsOneColour(Bitmap bitmap) {
			Color colorFirst=bitmap.GetPixel(0,0);
			for(int y=0;y<bitmap.Height;y+=3) {
				for(int x=0;x<bitmap.Width;x+=3) {
					if(bitmap.GetPixel(x,y)!=colorFirst) {
						return false;
					}
				}
			}
			return true;
		}

		private static void RunSta(Action<string> action) {
			string folder=Path.Combine(Path.GetTempPath(),"SoftphoneWindowTests_"+Guid.NewGuid().ToString("N"));
			Directory.CreateDirectory(folder);
			Exception? exception=null;
			Thread thread=new Thread(() => {
				try {
					action(folder);
				}
				catch(Exception ex) {
					exception=ex;
				}
			});
			thread.SetApartmentState(ApartmentState.STA);
			thread.Start();
			thread.Join();
			try {
				Directory.Delete(folder,true);
			}
			catch(IOException) {
				//a temp folder only
			}
			if(exception!=null) {
				throw new AssertFailedException("The window test failed: "+exception,exception);
			}
		}
		#endregion Helpers
	}
}
