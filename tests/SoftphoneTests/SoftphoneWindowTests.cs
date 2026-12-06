// The softphone's windows (docs/specs/crm.md, section 4.1.5): a layout audit of each state at 100% and 150% without drawing (every control
// inside the client area, no two overlapping, no label's text cut), the gallery at 100% and 150% (opt-in: OPMS_SOFTPHONE_GALLERY names the
// folder) and the how-to pictures (opt-in: OPMS_UI_DOC_SCREENSHOTS). The windows run on a fake library (EngineTests' FakeSipLibrary):
// no phone system, no sound device; a fictional server and 555-01xx numbers. And the panel state, without a window.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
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
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.Comm;

namespace OpenPmsDentalBusiness.Softphone.Tests {
	[TestClass]
	public class SoftphoneWindowTests {
		private const BindingFlags FlagsMember=BindingFlags.Instance|BindingFlags.NonPublic|BindingFlags.Public;
		///<summary>The states drawn: the file name part.</summary>
		private static readonly string[] _arrayStates={ "settings-new","settings-saved","softphone-registered","softphone-connected","softphone-off","incoming",
			//CRM-3c: the dial prefix from the OpenPMS API (and without it), the extension to send, a click to call while a call is up.
			"settings-prefix","settings-noapi","settings-norecord","softphone-extension","softphone-busy",
			//CRM-3b (crm.md 13.11): the notice's caller band in each case, the softphone window's band, Got their number? and the line.
			"incoming-number-only","incoming-looking-up","incoming-patient","incoming-patient-contact","incoming-several","incoming-more","incoming-contact-lead",
			"incoming-contact-spam","incoming-business","incoming-new","incoming-nocallerid","incoming-practice-line","incoming-timed-out","incoming-api-down",
			"call-connected-patient","call-outgoing-patient","call-nocallerid-number","line-text","line-none" };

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
					("incoming","howto-softphone-incoming.png"),
					//CRM-3b: docs/how-to/see-who-is-calling.md
					("incoming-patient-contact","howto-softphone-caller.png"),("call-connected-patient","howto-softphone-caller-call.png"),
					("call-nocallerid-number","howto-softphone-got-their-number.png") })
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
				//CRM-3b's states run as the program does: the softphone's events and results on this (the window's) thread, through its context.
				bool isCrm3b=IsCrm3bState(state);
				SynchronizationContext? synchronizationContext=null;
				if(isCrm3b) {
					synchronizationContext=new WindowsFormsSynchronizationContext();
					SynchronizationContext.SetSynchronizationContext(synchronizationContext);
				}
				CallerTests.FakeLookup? fakeLookup=isCrm3b ? GalleryLookup(state) : null;
				CallerTests.FakeReporter? fakeReporter=isCrm3b ? new CallerTests.FakeReporter() : null;
				SoftphoneService service=new SoftphoneService(SoftphoneSettingsFile.GetPath(folderState),Path.Combine(folderState,SoftphoneAudioSettings.FileName),
					() => pathLibrary,x => fake,synchronizationContext,null,null,fakeLookup,fakeReporter,
					state=="line-text" ? new FakeLineSource() : null);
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
				if(state.StartsWith("softphone",StringComparison.Ordinal) && state!="softphone-off" || state=="incoming" || isCrm3b) {
					service.StartAsync().GetAwaiter().GetResult();
					service.Engine!.WaitForRegistrationAsync(TimeSpan.FromSeconds(10)).GetAwaiter().GetResult();
				}
				if(isCrm3b) {
					return CreateCrm3b(windowState,state,service,fake);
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

			///<summary>CRM-3b (crm.md 13.11): the notice's states, the softphone window's caller band, Got their number? and the line.</summary>
			private static WindowState CreateCrm3b(WindowState windowState,string state,SoftphoneService service,FakeSipLibrary fake) {
				if(state.StartsWith("incoming-",StringComparison.Ordinal)) {
					string from=state=="incoming-nocallerid" ? "\"Anonymous\" <sip:anonymous@anonymous.invalid>"
						: state=="incoming-practice-line" ? "\"MAIN LINE\" <sip:5555550100@pbx.example.com>"
						: "\"WIRELESS CALLER\" <sip:5555550142@pbx.example.com>";
					fake.Push(new SipEvent(SipEventKind.IncomingCall,3,0,0,0,from));
					WaitUntil(() => service.Engine!.Calls.Count==1);
					SoftphoneCall call=service.Engine!.Calls[0];
					CallerViewState callerViewStateExpected=ExpectedState(state);
					WaitUntil(() => service.GetCallerView(call.ClientCallKey).State==callerViewStateExpected);
					windowState.Form=new FormSoftphoneIncoming(service,call);
					return windowState;
				}
				FormSoftphone formSoftphone;
				switch(state) {
					case "call-connected-patient":
					case "call-nocallerid-number": {
							bool isHidden=state=="call-nocallerid-number";
							fake.Push(new SipEvent(SipEventKind.IncomingCall,3,0,0,0,isHidden ? "<sip:anonymous@anonymous.invalid>" : "\"WIRELESS CALLER\" <sip:5555550142@pbx.example.com>"));
							WaitUntil(() => service.Engine!.Calls.Count==1);
							SoftphoneCall call=service.Engine!.Calls[0];
							service.Engine.AnswerAsync(call.CallId).GetAwaiter().GetResult();
							WaitUntil(() => service.Engine.Calls.Any(x => x.IsConnected));
							if(isHidden) {
								WaitUntil(() => service.IsCallReported(call.ClientCallKey));
							}
							else {
								WaitUntil(() => service.GetCallerView(call.ClientCallKey).State==CallerViewState.Matched);
							}
							formSoftphone=new FormSoftphone(service);
							if(isHidden) {
								formSoftphone.SetGotNumberForTest("(555) 555-0147");
							}
							break;
						}
					case "call-outgoing-patient": {
							SoftphoneCall call=service.PlaceCallAsync(new SoftphoneDialRequest("5555550123",patNum:11) { Kind=CallKind.Home }).GetAwaiter().GetResult();
							WaitUntil(() => service.GetCallerView(call.ClientCallKey).State==CallerViewState.Matched && service.Engine!.Calls.Any(x => x.IsConnected));
							formSoftphone=new FormSoftphone(service);
							break;
						}
					default://line-text, line-none
						formSoftphone=new FormSoftphone(service);
						formSoftphone.ShowLine(state=="line-text" ? FakeLineSource.LineText : null);
						break;
				}
				windowState.Form=formSoftphone;
				return windowState;
			}

			private static CallerViewState ExpectedState(string state) {
				switch(state) {
					case "incoming-number-only": return CallerViewState.None;
					case "incoming-looking-up": return CallerViewState.LookingUp;
					case "incoming-new": return CallerViewState.NoMatch;
					case "incoming-nocallerid": return CallerViewState.NoCallerId;
					case "incoming-practice-line": return CallerViewState.PracticeLine;
					case "incoming-timed-out": return CallerViewState.TimedOut;
					case "incoming-api-down": return CallerViewState.Unavailable;
					default: return CallerViewState.Matched;
				}
			}

			///<summary>Waits for the softphone, handling the window thread's messages meanwhile (its events and results come through them).</summary>
			private static void WaitUntil(Func<bool> condition) {
				DateTime deadline=DateTime.UtcNow.AddSeconds(10);
				while(!condition()) {
					if(DateTime.UtcNow>deadline) {
						throw new TimeoutException("The softphone did not reach the state.");
					}
					Application.DoEvents();
					Thread.Sleep(10);
				}
			}

			public void Dispose() {
				Form?.Dispose();
				if(_softphoneService!=null) {
					System.Threading.Tasks.Task task=_softphoneService.StopAsync();
					WaitUntil(() => task.IsCompleted);
				}
			}
		}

		private static bool IsCrm3bState(string state) {
			return state.StartsWith("incoming-",StringComparison.Ordinal) || state.StartsWith("call-",StringComparison.Ordinal) || state.StartsWith("line-",StringComparison.Ordinal);
		}

		///<summary>The lookup of each CRM-3b state: synthetic patients, contacts and businesses (fictional names, 555-01xx numbers) through
		///CallerViewBuilder, as the API's match would give them.</summary>
		private static CallerTests.FakeLookup? GalleryLookup(string state) {
			CallerViewOptions callerViewOptions=new CallerViewOptions { CanAddContact=true,FuncUserName=x => "frontdesk" };
			CommPhoneMatch match;
			switch(state) {
				case "incoming-number-only":
				case "line-text":
				case "line-none":
					return null;//CRM-3a's: nothing looked up
				case "incoming-looking-up":
					return new CallerTests.FakeLookup { Gate=new System.Threading.Tasks.TaskCompletionSource<CallerView>() };
				case "incoming-timed-out":
					return new CallerTests.FakeLookup { Result=CallerView.TimedOut };
				case "incoming-api-down":
					return new CallerTests.FakeLookup { InitialView=CallerView.Unavailable };
				case "incoming-nocallerid":
				case "call-nocallerid-number":
					return new CallerTests.FakeLookup();
				case "incoming-patient":
				case "call-connected-patient":
				case "call-outgoing-patient":
					match=CallerTests.Match(CallerTests.Patient(11,"Jane Example","WirelessPhone",true));
					break;
				case "incoming-patient-contact":
					match=CallerTests.Match(CallerTests.Patient(11,"Jane Example","WirelessPhone",true),CallerTests.Contact(5,"Jane Example","ExistingPatient","MissedCall","Voicemail"));
					break;
				case "incoming-several":
					match=CallerTests.Match(CallerTests.Patient(11,"Jane Example"),CallerTests.Patient(12,"John Example"),
						new CommPhoneMatchBusinessesItem { Kind="Carrier",Key=3,Name="Example Dental Insurance" });
					break;
				case "incoming-more":
					match=CallerTests.Match(CallerTests.Patient(11,"Jane Example"),CallerTests.Patient(12,"John Example"),CallerTests.Patient(13,"Jamie Example"),
						CallerTests.Patient(14,"Jordan Example"),new CommPhoneMatchBusinessesItem { Kind="Pharmacy",Key=4,Name="Example Pharmacy" });
					break;
				case "incoming-contact-lead": {
						CommContact commContact=CallerTests.Contact(5,"Alex Sample","Lead","MissedCall");
						commContact.AssignedUserNum=7;
						match=CallerTests.Match(commContact);
						break;
					}
				case "incoming-contact-spam": {
						CommContact commContact=CallerTests.Contact(6,"","Spam");
						commContact.CallerName="SALES CALL";
						match=CallerTests.Match(commContact);
						break;
					}
				case "incoming-business":
					match=CallerTests.Match(new CommPhoneMatchBusinessesItem { Kind="Carrier",Key=3,Name="Example Dental Insurance" },
						new CommPhoneMatchBusinessesItem { Kind="Referral",Key=2,Name="Example Orthodontics" });
					break;
				case "incoming-practice-line":
					match=CallerTests.Match();
					match.IsPracticeLine=true;
					break;
				default://incoming-new
					match=CallerTests.Match();
					break;
			}
			return new CallerTests.FakeLookup { Result=CallerViewBuilder.Build(match,callerViewOptions) };
		}

		///<summary>The API's line text for this workstation with a line that is not registered (line-text).</summary>
		private sealed class FakeLineSource:ISoftphoneLineSource {
			public static readonly SoftphoneLineText LineText=SoftphoneLineTextBuilder.Build(
				new CommSoftphone { ComputerNum=3,Server="pbx.example.com",Transport="Tls",DisplayName="Front desk",Extension="201",LineNums=new List<long> { 1 } },
				new List<CommLine> { new CommLine { LineNum=1,Name="Main line",PhoneNumber="+15555550100",CanCall=true,State="Down",StateDetail="not registered" } })!;

			public System.Threading.Tasks.Task<SoftphoneLineText?> GetLineTextAsync(CancellationToken cancellationToken) {
				return System.Threading.Tasks.Task.FromResult<SoftphoneLineText?>(LineText);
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
			//CRM-3b: the caller band's controls share fixed places (a list over the text rows, buttons in one slot): only the shown ones count.
			List<Control> listControls=root.Controls.Cast<Control>().Where(IsShown).ToList();
			foreach(Control control in listControls) {
				if(control.Left<0 || control.Top<0 || control.Right>root.ClientSize.Width || control.Bottom>root.ClientSize.Height) {
					listProblems.Add(control.Name+" is outside the window ("+control.Bounds+" in "+root.ClientSize+")");
				}
				if(control is Label labelEllipsis && labelEllipsis.AutoEllipsis && labelEllipsis.Text!="") {
					//CRM-3b: one row, a long text cut with an ellipsis and whole in its tool tip (crm.md 13.11): the row must hold one line, and the
					//gallery's texts must fit (a cut shows as a problem, so every state is drawn whole).
					Size sizeLine=TextRenderer.MeasureText(labelEllipsis.Text,labelEllipsis.Font);
					if(sizeLine.Height>labelEllipsis.Height+1) {
						listProblems.Add(control.Name+"'s line is taller than its row ("+sizeLine.Height+" px for "+labelEllipsis.Height+" px)");
					}
					if(sizeLine.Width>labelEllipsis.Width) {
						listProblems.Add(control.Name+"'s text is cut by its ellipsis ("+sizeLine.Width+" px for "+labelEllipsis.Width+" px): "+labelEllipsis.Text);
					}
				}
				else if(control is Label label && label.Text!="") {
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

		///<summary>Whether the window shows control (its own Visible setting, read before the window is shown: Control.Visible is false for every
		///control until then).</summary>
		private static bool IsShown(Control control) {
			MethodInfo? methodInfo=typeof(Control).GetMethods(BindingFlags.Instance|BindingFlags.NonPublic)
				.FirstOrDefault(x => x.Name=="GetState" && x.GetParameters().Length==1);
			if(methodInfo==null) {
				return control.Visible || !control.IsHandleCreated;
			}
			Type typeParameter=methodInfo.GetParameters()[0].ParameterType;
			object flagVisible=typeParameter.IsEnum ? Enum.ToObject(typeParameter,2) : (object)2;//States.Visible
			return (bool)methodInfo.Invoke(control,new[] { flagVisible })!;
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
			Bitmap? bitmapPrevious=null;
			for(int attempt=0;attempt<20;attempt++) {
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
				//CRM-3b: taken only once two pictures in a row are the same, so a window still painting (the softphone's events arrive through the
				//window's messages) is never caught half drawn.
				if(!IsOneColour(bitmapWindow) && bitmapPrevious!=null && IsSame(bitmapPrevious,bitmapWindow)) {
					break;
				}
				bitmapPrevious?.Dispose();
				bitmapPrevious=(Bitmap)bitmapWindow.Clone();
			}
			bitmapPrevious?.Dispose();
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

		private static bool IsSame(Bitmap bitmapA,Bitmap bitmapB) {
			if(bitmapA.Size!=bitmapB.Size) {
				return false;
			}
			for(int y=0;y<bitmapA.Height;y+=2) {
				for(int x=0;x<bitmapA.Width;x+=2) {
					if(bitmapA.GetPixel(x,y)!=bitmapB.GetPixel(x,y)) {
						return false;
					}
				}
			}
			return true;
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
