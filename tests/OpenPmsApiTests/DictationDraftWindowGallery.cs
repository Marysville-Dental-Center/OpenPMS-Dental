// SCRIBE-3 (docs/specs/scribe-structured-entry.md, section 5): the Dictation window with the practice's drafts on, in every state, built from the real
// flow and drafts over the fake API. Always: each state's layout (nothing cut, nothing over another, nothing outside the window) and its buttons, and
// what clicks and typing do. Opt-in, the gallery: OPMS_DRAFTS_GALLERY names the folder; each state is drawn off screen at 100% and 150%. Run it alone
// (WpfGalleryKit.RendersWpf). Nothing is shown on the screen, no microphone is opened, no language model is asked. Fictional patients only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.Json.Nodes;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDental;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.Speech;
using WpfControls.UI;

namespace OpenPmsApi.Tests {
	[TestClass]
	public class DictationDraftWindowGallery {
		public const string VARIABLE_FOLDER="OPMS_DRAFTS_GALLERY";
		private const long _numComposite=61;
		private static readonly string _textComposite="Tooth: "+DraftKit.Prompt("Tooth")+"\r\nAnesthetic: "+DraftKit.Prompt("Anesthetic")+"\r\nIsolation: "
			+DraftKit.Prompt("Isolation")+"\r\nShade: "+DraftKit.Prompt("Shade")+"\r\nPost-op: "+DraftKit.Prompt("Post op")+"\r\nThe patient left in good condition.";

		private sealed class WindowState {
			public string Name="";
			///<summary>The buttons from the right, and the one at the left.</summary>
			public string Buttons="Add to Note|Dictate Again|Play";
			public string ButtonLeft="Throw Away";
			public Action<DictationRig,DictationDrafts> ActionReach=(x,y) => { };
			public Action<FrmDictation>? ActionShown;
			public Action<DictationWindowOptions>? ActionOptions;
			public DictationDraftChoice Choice=new DictationDraftChoice(DictationView.AsDictated,_numComposite,"Composite filling");
			public string Text=DraftKit.Dictated;
			///<summary>The API has the Features TemplateAnswers and PlaceholderKinds.</summary>
			public bool HasFeatures;
			///<summary>The dictation's passages came with it, and this computer plays.</summary>
			public bool HasPassages;
		}

		[TestInitialize]
		public void Initialize() {
			DraftKit.SetAutoNotes(new[] { new AutoNote { AutoNoteNum=_numComposite,AutoNoteName="Composite filling",MainText=_textComposite },
				new AutoNote { AutoNoteNum=60,AutoNoteName="Posterior composite with everything we write down",MainText=string.Join("\r\n",
				Enumerable.Repeat(_textComposite,3)) } },new[] { DraftKit.Control("Post op","Text","Post-operative instructions","") });
		}

		[TestCleanup]
		public void Cleanup() {
			DraftKit.ClearAutoNotes();
		}

		private static T Find<T>(FrmDictation frmDictation,string name) where T:class {
			return (T)frmDictation.FindName(name);
		}

		private static void Raise(object control,string name) {
			((EventHandler?)control.GetType().GetField(name,BindingFlags.Instance|BindingFlags.NonPublic)!.GetValue(control))?.Invoke(control,EventArgs.Empty);
		}

		///<summary>A click on a line of what to check.</summary>
		private static void ClickCheck(FrmDictation frmDictation,int index) {
			Grid grid=Find<Grid>(frmDictation,"gridChecks");
			grid.SetSelected(index);
			Raise(grid,"SelectionCommitted");
		}

		///<summary>A click of the mouse on a character of a text: where the cursor goes, and what the window does with it.</summary>
		internal static void ClickText(FrmDictation frmDictation,string nameTextBox,int index) {
			TextBox textBox=Find<TextBox>(frmDictation,nameTextBox);
			textBox.SelectionStart=index;
			typeof(FrmDictation).GetMethod("ClickText",BindingFlags.Instance|BindingFlags.NonPublic)!.Invoke(frmDictation,new object[] { textBox,index });
		}

		private static void ClickText(FrmDictation frmDictation,string nameTextBox,string words) {
			ClickText(frmDictation,nameTextBox,Find<TextBox>(frmDictation,nameTextBox).Text.IndexOf(words,StringComparison.Ordinal)+1);
		}

		///<summary>The words underlined as heard, in the text above or the dictation below.</summary>
		private static string GetHeard(FrmDictation frmDictation,bool isBelow) {
			object markLayer=typeof(FrmDictation).GetField(isBelow ? "_dictationMarkLayerWords" : "_dictationMarkLayer",BindingFlags.Instance|BindingFlags.NonPublic)!.GetValue(frmDictation)!;
			(int start,int length)=((int,int))markLayer.GetType().GetProperty("Heard")!.GetValue(markLayer)!;
			return Find<TextBox>(frmDictation,isBelow ? "textDictated" : "textTranscript").Text.Substring(start,length);
		}

		private static void Tick(FrmDictation frmDictation) {
			typeof(FrmDictation).GetMethod("TickNow",BindingFlags.Instance|BindingFlags.NonPublic)!.Invoke(frmDictation,null);
		}

		private static void Close(FrmDictation frmDictation) {
			typeof(FrmDictation).GetMethod("FrmDictation_FormClosing",BindingFlags.Instance|BindingFlags.NonPublic)!
				.Invoke(frmDictation,new object?[] { frmDictation,new System.ComponentModel.CancelEventArgs() });
		}

		private static List<WindowState> GetStates() {
			Action<DictationRig,DictationDrafts> summary=(rig,drafts) => drafts.Show(DictationView.Summary);
			Action<DictationRig,DictationDrafts> template=(rig,drafts) => drafts.SetTemplate(_numComposite,"Composite filling");
			return new List<WindowState> {
				new WindowState { Name="01-as-dictated" },
				new WindowState { Name="02-summary-making",Buttons="Add as Dictated|Dictate Again|Play",ActionReach=(rig,drafts) => {
					rig.IsHeld=true;
					summary(rig,drafts);
				} },
				new WindowState { Name="03-summary",ActionReach=summary },
				new WindowState { Name="04-summary-words-found",ActionReach=summary,ActionShown=x => {
					TextBox textBox=Find<TextBox>(x,"textTranscript");
					textBox.SelectionStart=textBox.Text.IndexOf("carpules",StringComparison.Ordinal);
				} },
				new WindowState { Name="05-summary-line-to-check",ActionReach=summary,ActionShown=x => ClickCheck(x,0) },
				new WindowState { Name="06-summary-nothing-to-check",ActionReach=(rig,drafts) => {
					rig.Fake.FuncDraft=(x,y) => DraftKit.Summary(Array.Empty<string>(),DraftKit.Sentence(y,"#3 OD composite, shade A2.","number three, occlusal and distal","Shade A2"),
						DraftKit.Sentence(y,"Patient tolerated the procedure well.","The patient tolerated the procedure well"));
					summary(rig,drafts);
				} },
				new WindowState { Name="07-summary-corrected",ActionReach=(rig,drafts) => {
					drafts.SetText(drafts.Text+" Shade confirmed.");
					summary(rig,drafts);
				},ActionShown=x => {
					TextBox textBox=Find<TextBox>(x,"textTranscript");
					textBox.Text=textBox.Text.Replace(" Post-operative instructions were given."," Post-operative instructions were given in writing.",StringComparison.Ordinal);
				} },
				new WindowState { Name="08-summary-provider-away",Buttons="Add as Dictated|Dictate Again|Play",ActionReach=(rig,drafts) => {
					rig.Fake.DraftRefusal=(503,"provider_unavailable");
					summary(rig,drafts);
				} },
				new WindowState { Name="09-summary-not-sent",Buttons="Add as Dictated|Dictate Again|Play",ActionReach=(rig,drafts) => {
					rig.Fake.DraftRefusal=(422,"redaction_unsafe");
					summary(rig,drafts);
				} },
				new WindowState { Name="10-template-choose",Buttons="Add as Dictated|Dictate Again|Play",Choice=new DictationDraftChoice(),
					ActionReach=(rig,drafts) => drafts.Show(DictationView.FilledTemplate) },
				new WindowState { Name="11-template-making",Buttons="Add as Dictated|Dictate Again|Play",ActionReach=(rig,drafts) => {
					rig.IsHeld=true;
					template(rig,drafts);
				} },
				new WindowState { Name="12-template-filled",ActionReach=template },
				new WindowState { Name="13-template-line-to-check",ActionReach=template,ActionShown=x => ClickCheck(x,0) },
				new WindowState { Name="14-template-answers-not-used",ActionReach=(rig,drafts) => {
					rig.Fake.FuncDraft=(x,y) => {
						JsonNode jsonNode=DraftKit.Answer(x,y);
						jsonNode["Fields"]!.AsArray().First(z => ((string?)z!["Prompt"])!.StartsWith("Shade",StringComparison.Ordinal))!["Value"]="B4";
						jsonNode["Questions"]=new JsonArray("Was the occlusal or the distal surface done first?");
						return jsonNode;
					};
					template(rig,drafts);
				} },
				new WindowState { Name="15-template-long",Text=string.Join("\r\n\r\n",Enumerable.Repeat(DraftKit.Dictated,5)),
					Choice=new DictationDraftChoice(DictationView.FilledTemplate,60,"Posterior composite with everything we write down") },
				new WindowState { Name="16-template-old-dictation",Buttons="Add as Dictated|Dictate Again|Play",ActionReach=(rig,drafts) => {
					_flow!.Job!.Kind="Note";
					template(rig,drafts);
				} },
				new WindowState { Name="17-add-with-marks-left",Buttons="Go Back|Add to Note",ButtonLeft="",ActionReach=summary,ActionShown=x => x.Press("Add to Note") },
				new WindowState { Name="18-another-template-with-changes",Buttons="Go Back|Fill Another",ButtonLeft="",ActionReach=template,
					ActionOptions=x => x.FuncPickTemplate=y => new AutoNote { AutoNoteNum=DraftKit.NumCrown,AutoNoteName="Crown Prep" },ActionShown=x => {
						TextBox textBox=Find<TextBox>(x,"textTranscript");
						textBox.Text=textBox.Text.Replace("A2","A3",StringComparison.Ordinal);
						Raise(Find<Button>(x,"butTemplate"),"Click");
					} },
				new WindowState { Name="19-summary-no-note",Buttons="Copy Text|Dictate Again|Play",ActionReach=summary,ActionOptions=x => x.CanAddToNote=false,
					ActionShown=x => x.Notice(DictationTexts.Copied) },
				new WindowState { Name="20-summary-closed-elsewhere",Buttons="Copy Text|Close",ButtonLeft="",ActionReach=summary,ActionShown=x => {
					TextBox textBox=Find<TextBox>(x,"textTranscript");
					textBox.Text+=" Shade confirmed.";
					_rig!.Fake.SetState(_flow!.Job!.JobNum,"Accepted");
					_rig.Events.Send("speech.job.accepted",_flow.Job.JobNum);
				} },
				new WindowState { Name="21-as-dictated-throw-away",Buttons="Keep It",ActionShown=x => x.Press("Throw Away") },
				new WindowState { Name="22-as-dictated-heard",Buttons="Add to Note|Dictate Again|Stop",HasPassages=true,ActionShown=x => ClickText(x,"textTranscript","carpules") },
				new WindowState { Name="23-as-dictated-corrected-heard",Buttons="Add to Note|Dictate Again|Stop",HasPassages=true,ActionShown=x => {
					TextBox textBox=Find<TextBox>(x,"textTranscript");
					textBox.Text="Restoration done today. "+textBox.Text.Replace("Shade A2,","Shade A3 (confirmed),",StringComparison.Ordinal);
					ClickText(x,"textTranscript","confirmed");
				} },
				new WindowState { Name="24-summary-sentence-heard",Buttons="Add to Note|Dictate Again|Stop",HasPassages=true,ActionReach=summary,
					ActionShown=x => ClickText(x,"textTranscript","carpules") },
				new WindowState { Name="25-template-several-responses",HasFeatures=true,HasPassages=true,Text=DraftKit.Dictated+" Topical first.",ActionReach=(rig,drafts) => {
					rig.Fake.FuncDraft=(x,y) => {
						JsonNode jsonNode=DraftKit.Answer(x,y);
						jsonNode["Fields"]!.AsArray().First(z => ((string?)z!["Prompt"])!.StartsWith("Anesthetic",StringComparison.Ordinal))!["OptionIndexes"]=new JsonArray(2,0);
						return jsonNode;
					};
					template(rig,drafts);
				} },
				new WindowState { Name="26-summary-kinds-taken-out",HasFeatures=true,ActionReach=(rig,drafts) => {
					rig.Fake.FuncDraft=(x,y) => DraftKit.Summary(Array.Empty<string>(),DraftKit.Sentence(y,"#3 OD composite, shade A2.","number three, occlusal and distal","Shade A2"),
						DraftKit.Sentence(y,"The patient, born [birth date], tolerated the procedure well.","The patient tolerated the procedure well"),
						DraftKit.Sentence(y,"[patient] asked to be called at [phone].","The patient tolerated the procedure well"));
					summary(rig,drafts);
				} },
			};
		}

		private static DictationRig? _rig;
		private static DictationJobFlow? _flow;

		///<summary>The window of a state, laid out as it opens.</summary>
		private static FrmDictation Build(DictationRig rig,WindowState windowState) {
			_rig=rig;
			DictationDrafts drafts=DraftKit.Open(rig,out DictationJobFlow flow,windowState.Text,windowState.Choice,hasFeatures:windowState.HasFeatures,
				passages:windowState.HasPassages ? DraftKit.Passages : null);
			_flow=flow;
			flow.ProvNum=4;
			DictationWindowOptions options=new DictationWindowOptions(flow) {
				PatientName="Jane Sample",Where="Group note, 12/21/2026",Drafts=drafts,
				ListSpeakers=new List<KeyValuePair<long,string>> { new KeyValuePair<long,string>(4,"Robin Specimen, DMD") },
			};
			if(windowState.HasPassages) {
				options.SoundOutput=new FakeSoundOutput();
				options.TimeProvider=rig.Clock;
			}
			windowState.ActionOptions?.Invoke(options);
			windowState.ActionReach(rig,drafts);
			FrmDictation frmDictation=new FrmDictation(options);
			WpfGalleryKit.RaiseLoad(frmDictation);
			WpfGalleryKit.LayOut(frmDictation);
			windowState.ActionShown?.Invoke(frmDictation);
			frmDictation.RefreshSpeaker();
			WpfGalleryKit.LayOut(frmDictation);
			return frmDictation;
		}

		private static void End(DictationRig rig,FrmDictation frmDictation) {
			rig.IsHeld=false;
			rig.RunBackground();
			frmDictation.CloseNow();
			frmDictation.Flow.Dispose();
		}

		private static string GetButtons(FrmDictation frmDictation) {
			return string.Join("|",new[] { "butFirst","butSecond","butThird" }.Select(x => Find<Button>(frmDictation,x)).Where(x => x.Visible).Select(x => x.Text));
		}

		[TestMethod]
		public void EveryState_IsLaidOutWhole_WithItsButtons() {
			WpfGalleryKit.RunSta(() => {
				List<string> listProblems=new List<string>();
				foreach(WindowState windowState in GetStates()) {
					using DictationRig rig=new DictationRig();
					FrmDictation frmDictation=Build(rig,windowState);
					listProblems.AddRange(WpfGalleryKit.Audit(frmDictation).Select(x => windowState.Name+": "+x));
					if(GetButtons(frmDictation)!=windowState.Buttons) {
						listProblems.Add(windowState.Name+": the buttons are "+GetButtons(frmDictation));
					}
					Button butLeft=Find<Button>(frmDictation,"butLeft");
					if((butLeft.Visible ? butLeft.Text : "")!=windowState.ButtonLeft) {
						listProblems.Add(windowState.Name+": the button at the left is "+(butLeft.Visible ? butLeft.Text : "none"));
					}
					End(rig,frmDictation);
				}
				Assert.AreEqual(0,listProblems.Count,string.Join("\n",listProblems));
			});
		}

		private static void Run(WindowState windowState,Action<DictationRig,FrmDictation> action) {
			WpfGalleryKit.RunSta(() => {
				using DictationRig rig=new DictationRig();
				FrmDictation frmDictation=Build(rig,windowState);
				action(rig,frmDictation);
				End(rig,frmDictation);
			});
		}

		private static WindowState GetState(string name) {
			return GetStates().Single(x => x.Name==name);
		}

		[TestMethod]
		public void WithDraftsOff_TheWindowIsAsBefore() {
			WpfGalleryKit.RunSta(() => {
				using DictationRig rig=new DictationRig();
				DictationJobFlow flow=rig.MakeReady(DraftKit.Dictated);
				FrmDictation frmDictation=new FrmDictation(new DictationWindowOptions(flow) { PatientName="Jane Sample" });
				Assert.AreEqual(316d,frmDictation.Height);
				WpfGalleryKit.RaiseLoad(frmDictation);
				WpfGalleryKit.LayOut(frmDictation);
				foreach(string name in new[] { "labelShow","comboShow","labelTemplate","butTemplate","labelDraft","butTryAgain","gridChecks","labelDictated","textDictated" }) {
					Assert.AreNotEqual(System.Windows.Visibility.Visible,Find<System.Windows.FrameworkElement>(frmDictation,name).Visibility,name);
				}
				TextBox textBox=Find<TextBox>(frmDictation,"textTranscript");
				Assert.AreEqual(new System.Windows.Point(8,83),textBox.TranslatePoint(new System.Windows.Point(0,0),frmDictation));
				Assert.AreEqual(316d-83-48,textBox.ActualHeight);
				frmDictation.CloseNow();
				flow.Dispose();
			});
		}

		[TestMethod]
		public void AClickOnAMark_SelectsItsWords_InTheDraftAndInTheDictation() {
			Run(GetState("03-summary"),(rig,frmDictation) => {
				TextBox textDraft=Find<TextBox>(frmDictation,"textTranscript");
				TextBox textDictated=Find<TextBox>(frmDictation,"textDictated");
				Assert.AreEqual(DraftKit.Dictated,textDictated.Text);
				Assert.IsTrue(textDictated.ReadOnly);
				textDraft.SelectionStart=2;
				Assert.AreEqual("Composite on number three, occlusal and distal",textDictated.SelectedText);
				textDraft.SelectionStart=textDraft.Text.IndexOf("Post-operative",StringComparison.Ordinal)+3;
				Assert.AreEqual("",textDictated.SelectedText,"Nothing in the dictation says it.");
				ClickCheck(frmDictation,0);
				Assert.AreEqual("Post-operative instructions were given.",textDraft.SelectedText);
			});
			Run(GetState("12-template-filled"),(rig,frmDictation) => {
				ClickCheck(frmDictation,0);
				Assert.AreEqual("Lidocaine 1:100,000",Find<TextBox>(frmDictation,"textTranscript").SelectedText);
				Assert.AreEqual("Two carpules of lidocaine",Find<TextBox>(frmDictation,"textDictated").SelectedText);
			});
		}

		#region Played from a passage
		private static double GetSeconds(byte[] arrayFile) {
			return (arrayFile.Length-PcmWavFile.HeaderBytes)/32000d;
		}

		///<summary>A window whose dictation is 16 seconds long, a passage every 4 seconds.</summary>
		private static void RunHeard(string name,Action<DictationRig,FrmDictation,FakeSoundOutput> action,Action<WindowState>? actionState=null) {
			WindowState windowState=GetState(name);
			windowState.HasPassages=true;
			FakeSoundOutput fakeSoundOutput=new FakeSoundOutput();
			windowState.ActionOptions=x => x.SoundOutput=fakeSoundOutput;
			actionState?.Invoke(windowState);
			Run(windowState,(rig,frmDictation) => action(rig,frmDictation,fakeSoundOutput));
		}

		[TestMethod]
		public void AClickInTheDictatedText_PlaysFromItsPassage_AndTheOneHeardIsShown() {
			RunHeard("01-as-dictated",(rig,frmDictation,fakeSoundOutput) => {
				Assert.AreEqual(DictationTexts.PlayFromPassage,Find<Button>(frmDictation,"butThird").ToolTipText);
				Assert.AreEqual("",GetHeard(frmDictation,isBelow:false));
				ClickText(frmDictation,"textTranscript","carpules");
				Assert.AreEqual(12d,GetSeconds(fakeSoundOutput.ListPlayed.Single()));
				StringAssert.EndsWith(GetButtons(frmDictation),"|Stop");
				Assert.AreEqual("Two carpules of lidocaine, rubber dam.",GetHeard(frmDictation,isBelow:false));
				rig.Clock.Advance(TimeSpan.FromSeconds(4.5));
				Tick(frmDictation);
				Assert.AreEqual("Shade A2, occlusion adjusted.",GetHeard(frmDictation,isBelow:false),"It goes on to the next.");
				//Another place: what plays is replaced, and its end, which comes late, ends nothing.
				Action actionEndedFirst=fakeSoundOutput.ActionEnded;
				ClickText(frmDictation,"textTranscript","Composite");
				Assert.AreEqual(16d,GetSeconds(fakeSoundOutput.ListPlayed.Last()));
				Assert.AreEqual(1,fakeSoundOutput.CountStopped);
				Assert.AreEqual("Composite on number three, occlusal and distal.",GetHeard(frmDictation,isBelow:false));
				actionEndedFirst();
				System.Windows.Threading.Dispatcher.CurrentDispatcher.Invoke(() => { },System.Windows.Threading.DispatcherPriority.Background);
				StringAssert.EndsWith(GetButtons(frmDictation),"|Stop");
				fakeSoundOutput.ActionEnded();
				System.Windows.Threading.Dispatcher.CurrentDispatcher.Invoke(() => { },System.Windows.Threading.DispatcherPriority.Background);
				StringAssert.EndsWith(GetButtons(frmDictation),"|Play");
				Assert.AreEqual("",GetHeard(frmDictation,isBelow:false));
				//Play is the whole recording, Stop stops it.
				Assert.IsTrue(frmDictation.Press("Play"));
				Assert.AreEqual(16d,GetSeconds(fakeSoundOutput.ListPlayed.Last()));
				Assert.IsTrue(frmDictation.Press("Stop"));
				Assert.AreEqual("",GetHeard(frmDictation,isBelow:false));
				Assert.IsFalse(frmDictation.HasCorrectedText,"Nothing of it changes the text.");
			});
		}

		[TestMethod]
		public void AClickInACorrectedText_PlaysItsPassage_AndWhatWasTypedPlaysNothing() {
			foreach(bool areDraftsOn in new[] { true,false }) {
				RunHeard("01-as-dictated",(rig,frmDictation,fakeSoundOutput) => {
					TextBox textBox=Find<TextBox>(frmDictation,"textTranscript");
					textBox.Text="Typed by hand. "+textBox.Text.Replace("Shade A2,","Shade A3 (confirmed),",StringComparison.Ordinal);
					ClickText(frmDictation,"textTranscript","hand");
					Assert.AreEqual(0,fakeSoundOutput.ListPlayed.Count);
					ClickText(frmDictation,"textTranscript","confirmed");
					Assert.AreEqual(8d,GetSeconds(fakeSoundOutput.ListPlayed.Single()));
					Assert.AreEqual("Shade A3 (confirmed), occlusion adjusted.",GetHeard(frmDictation,isBelow:false));
					textBox.Text="More. "+textBox.Text;
					Tick(frmDictation);
					Assert.AreEqual("Shade A3 (confirmed), occlusion adjusted.",GetHeard(frmDictation,isBelow:false),"Its words moved.");
				},x => {
					Action<DictationWindowOptions> action=x.ActionOptions!;
					x.ActionOptions=y => {
						action(y);
						y.Drafts=areDraftsOn ? y.Drafts : null;
					};
				});
			}
		}

		[TestMethod]
		public void AClickInADraft_PlaysFromWhereItsWordsWereSaid() {
			RunHeard("03-summary",(rig,frmDictation,fakeSoundOutput) => {
				Assert.AreEqual(DictationDraftTexts.DictatedTitleHeard,Find<Label>(frmDictation,"labelDictated").Text);
				ClickText(frmDictation,"textTranscript","Occlusion adjusted");
				Assert.AreEqual(8d,GetSeconds(fakeSoundOutput.ListPlayed.Single()));
				Assert.AreEqual("occlusion adjusted",Find<TextBox>(frmDictation,"textDictated").SelectedText);
				Assert.AreEqual("Shade A2, occlusion adjusted.",GetHeard(frmDictation,isBelow:true));
				Assert.AreEqual("",GetHeard(frmDictation,isBelow:false),"The draft itself was not said.");
				ClickText(frmDictation,"textTranscript","Post-operative");
				Assert.AreEqual(1,fakeSoundOutput.ListPlayed.Count,"Nothing in the dictation says it.");
				ClickText(frmDictation,"textDictated","tolerated");
				Assert.AreEqual(4d,GetSeconds(fakeSoundOutput.ListPlayed.Last()));
				Assert.AreEqual("The patient tolerated the procedure well.",GetHeard(frmDictation,isBelow:true));
			});
			RunHeard("12-template-filled",(rig,frmDictation,fakeSoundOutput) => {
				ClickText(frmDictation,"textTranscript","Lidocaine");
				Assert.AreEqual(12d,GetSeconds(fakeSoundOutput.ListPlayed.Single()));
				ClickText(frmDictation,"textTranscript","The patient left");
				Assert.AreEqual(1,fakeSoundOutput.ListPlayed.Count,"The auto note's own words were not dictated.");
			});
		}

		[TestMethod]
		public void AClickBesideTheText_IsAboutNoWord() {
			RunHeard("01-as-dictated",(rig,frmDictation,fakeSoundOutput) => {
				TextBox textBox=Find<TextBox>(frmDictation,"textTranscript");
				System.Windows.Controls.TextBox textBoxInner=(System.Windows.Controls.TextBox)textBox.FindName("textBox");
				int FindCharacter(System.Windows.Point point) {
					return (int)typeof(FrmDictation).GetMethod("FindCharacter",BindingFlags.Static|BindingFlags.NonPublic)!.Invoke(null,new object[] { textBox,point })!;
				}
				int index=textBox.Text.IndexOf("carpules",StringComparison.Ordinal);
				System.Windows.Rect rect=textBoxInner.GetRectFromCharacterIndex(index);
				System.Windows.Rect rectEnd=textBoxInner.GetRectFromCharacterIndex(textBox.Text.Length);
				Assert.AreEqual(index,FindCharacter(new System.Windows.Point(rect.Left+2,rect.Top+rect.Height/2)));
				Assert.AreEqual(-1,FindCharacter(new System.Windows.Point(rectEnd.Right+60,rectEnd.Top+rectEnd.Height/2)));
				Assert.AreEqual(-1,FindCharacter(new System.Windows.Point(rect.Left,rectEnd.Bottom+40)));
			});
		}

		[TestMethod]
		public void WithoutPassages_OrWhereItMayNotBePlayed_AClickPlaysNothing() {
			void Check(Action<DictationRig> actionRig,string tooltip) {
				RunHeard("01-as-dictated",(rig,frmDictation,fakeSoundOutput) => {
					ClickText(frmDictation,"textTranscript","carpules");
					Assert.AreEqual(0,fakeSoundOutput.ListPlayed.Count);
					Assert.AreEqual("",GetHeard(frmDictation,isBelow:false));
					Assert.AreEqual(tooltip,Find<Button>(frmDictation,"butThird").ToolTipText??"");
				},x => x.ActionReach=(rig,drafts) => actionRig(rig));
			}
			Check(rig => _flow!.Job!.Segments=null,"");
			Check(rig => _flow!.Job!.Segments!.Reverse(),"");
			Check(rig => _flow!.Job!.AuthorUserNum=99,DictationFolder.TextNotAuthor);
			//The file is gone: said, as with Play.
			RunHeard("01-as-dictated",(rig,frmDictation,fakeSoundOutput) => {
				Array.ForEach(rig.GetShareFiles(),File.Delete);
				ClickText(frmDictation,"textTranscript","carpules");
				Assert.AreEqual(DictationFolder.TextGone,Find<Label>(frmDictation,"labelProblem").Text);
				StringAssert.EndsWith(GetButtons(frmDictation),"|Play");
			});
			//Read while the user went on to something else: it is not played any more, and of two clicks the last counts.
			RunHeard("01-as-dictated",(rig,frmDictation,fakeSoundOutput) => {
				rig.IsHeld=true;
				ClickText(frmDictation,"textTranscript","Composite");
				ClickText(frmDictation,"textTranscript","tolerated");
				rig.RunBackground();
				Assert.AreEqual(4d,GetSeconds(fakeSoundOutput.ListPlayed.Single()));
				frmDictation.Press("Stop");
				ClickText(frmDictation,"textTranscript","Composite");
				frmDictation.Press("Throw Away");
				rig.RunBackground();
				Assert.AreEqual(1,fakeSoundOutput.ListPlayed.Count);
				ClickText(frmDictation,"textTranscript","Composite");
				Assert.AreEqual(1,fakeSoundOutput.ListPlayed.Count,"A question is asked.");
			});
		}
		#endregion Played from a passage

		[TestMethod]
		public void SeveralQuotes_AreShownOneAfterAnother() {
			WindowState windowState=GetState("06-summary-nothing-to-check");
			windowState.ActionReach=(rig,drafts) => {
				rig.Fake.FuncDraft=(x,y) => {
					JsonObject sentence=DraftKit.Sentence(y,"Composite, shade A2.","Composite on number three","Shade A2");
					sentence["Verified"]=false;
					return DraftKit.Summary(Array.Empty<string>(),sentence);
				};
				drafts.Show(DictationView.Summary);
			};
			Run(windowState,(rig,frmDictation) => {
				List<string> listShown=new List<string>();
				for(int i=0;i<3;i++) {
					ClickCheck(frmDictation,0);
					listShown.Add(Find<TextBox>(frmDictation,"textDictated").SelectedText);
				}
				CollectionAssert.AreEqual(new[] { "Composite on number three","Shade A2","Composite on number three" },listShown);
			});
		}

		[TestMethod]
		public void Typing_IsKept_WhenAnotherTextIsShown_AndClearsTheMark() {
			Run(GetState("03-summary"),(rig,frmDictation) => {
				ComboBox comboShow=Find<ComboBox>(frmDictation,"comboShow");
				TextBox textBox=Find<TextBox>(frmDictation,"textTranscript");
				Grid gridChecks=Find<Grid>(frmDictation,"gridChecks");
				Assert.AreEqual((int)DictationView.Summary,comboShow.SelectedIndex);
				Assert.AreEqual(2,gridChecks.ListGridRows.Count);
				string textCorrected=textBox.Text.Replace("instructions were given","instructions were given in writing",StringComparison.Ordinal);
				textBox.Text=textCorrected;
				Assert.AreEqual(1,gridChecks.ListGridRows.Count,"The question is left.");
				Assert.IsTrue(frmDictation.HasCorrectedText);
				comboShow.SelectedIndex=(int)DictationView.AsDictated;
				Raise(comboShow,"SelectionChangeCommitted");
				Assert.AreEqual(DraftKit.Dictated,textBox.Text);
				Assert.AreEqual(DraftKit.Dictated,frmDictation.CorrectedText,"What the host keeps as the dictated text.");
				Assert.IsTrue(frmDictation.HasCorrectedText,"The summary's changes are nowhere else.");
				Close(frmDictation);
				Assert.AreEqual(DictationTexts.AskChanges,Find<Label>(frmDictation,"labelStatus").Text);
				frmDictation.Press("Go Back");
				Assert.AreEqual(textCorrected,textBox.Text,"The text the question is about is the one shown.");
			});
		}

		[TestMethod]
		public void AddToNote_AddsWhatIsShown_AndWhileADraftIsMadeTheDictatedText() {
			foreach((string state,int presses,bool isDictated) in new[] { ("02-summary-making",1,true),("08-summary-provider-away",1,true),("10-template-choose",1,true),
				("03-summary",2,false) })
			{
				string textAdded="";
				WindowState windowState=GetState(state);
				windowState.ActionOptions=x => x.FuncAddToNote=y => {
					textAdded=y;
					return "";
				};
				Run(windowState,(rig,frmDictation) => {
					TextBox textBox=Find<TextBox>(frmDictation,"textTranscript");
					Assert.AreEqual(isDictated,textBox.ReadOnly,"Corrected as As Dictated.");
					string text=textBox.Text;
					for(int i=0;i<presses;i++) {
						Assert.AreEqual("",textAdded,"With marks left it asks first.");
						Assert.IsTrue(frmDictation.Press(isDictated ? "Add as Dictated" : "Add to Note"));
					}
					Assert.AreEqual(text,textAdded);
					Assert.AreEqual(isDictated,text==DraftKit.Dictated);
				});
			}
		}

		[TestMethod]
		public void FilledTemplate_AsksForTheAutoNote_WhenNoneWasUsedYet() {
			WindowState windowState=GetState("01-as-dictated");
			windowState.Choice=new DictationDraftChoice();
			AutoNote? autoNotePicked=null;
			int countAsked=0;
			windowState.ActionOptions=x => x.FuncPickTemplate=y => {
				countAsked++;
				return autoNotePicked;
			};
			Run(windowState,(rig,frmDictation) => {
				ComboBox comboShow=Find<ComboBox>(frmDictation,"comboShow");
				comboShow.SelectedIndex=(int)DictationView.FilledTemplate;
				Raise(comboShow,"SelectionChangeCommitted");
				Assert.AreEqual(1,countAsked);
				Assert.AreEqual(DictationDraftTexts.ChooseTemplate,Find<Label>(frmDictation,"labelDraft").Text);
				autoNotePicked=new AutoNote { AutoNoteNum=DraftKit.NumFilling,AutoNoteName="Filling" };
				Raise(Find<Button>(frmDictation,"butTemplate"),"Click");
				Assert.AreEqual("Filling",Find<Label>(frmDictation,"labelTemplate").Text);
				StringAssert.StartsWith(Find<TextBox>(frmDictation,"textTranscript").Text,"Tooth: #3");
				Assert.AreEqual(640d,frmDictation.Width,"The window has room for it.");
			});
		}

		///<summary>Closed on another computer: the corrected summary stays to be copied, alone, with nothing marked in it; what is typed after counts too.</summary>
		[TestMethod]
		public void ClosedElsewhere_KeepsTheCorrectedDraft_WithoutMarks() {
			Run(GetState("20-summary-closed-elsewhere"),(rig,frmDictation) => {
				TextBox textBox=Find<TextBox>(frmDictation,"textTranscript");
				StringAssert.EndsWith(textBox.Text,"Shade confirmed.");
				Assert.IsTrue(frmDictation.HasCorrectedText);
				Assert.IsFalse(Find<TextBox>(frmDictation,"textDictated").Visible);
				object markLayer=typeof(FrmDictation).GetField("_dictationMarkLayer",BindingFlags.Instance|BindingFlags.NonPublic)!.GetValue(frmDictation)!;
				(int start,int length) GetNow() {
					return ((int,int))markLayer.GetType().GetProperty("Now")!.GetValue(markLayer)!;
				}
				Assert.AreEqual(0,GetNow().length);
				textBox.SelectionStart=2;
				Assert.AreEqual(0,GetNow().length);
				textBox.Text+=" And more.";
				StringAssert.EndsWith(textBox.Text,"And more.");
				Assert.IsTrue(frmDictation.HasCorrectedText);
			});
		}

		[TestMethod]
		public void TryAgain_AsksAgain() {
			Run(GetState("08-summary-provider-away"),(rig,frmDictation) => {
				Assert.IsTrue(Find<Button>(frmDictation,"butTryAgain").Visible);
				rig.Fake.DraftRefusal=(0,"");
				Raise(Find<Button>(frmDictation,"butTryAgain"),"Click");
				Assert.IsFalse(Find<Button>(frmDictation,"butTryAgain").Visible);
				StringAssert.StartsWith(Find<TextBox>(frmDictation,"textTranscript").Text,"#3 OD composite");
			});
		}

		[TestMethod]
		public void Gallery_DictationWithDrafts_At100And150() {
			string? folder=Environment.GetEnvironmentVariable(VARIABLE_FOLDER);
			if(string.IsNullOrWhiteSpace(folder)) {
				Assert.Inconclusive("Opt-in: set "+VARIABLE_FOLDER+" to a folder.");
			}
			Directory.CreateDirectory(folder);
			WpfGalleryKit.RunSta(() => {
				if(!WpfGalleryKit.RendersWpf()) {
					Assert.Inconclusive("WPF draws nothing in this session (disconnected or locked).");
				}
				foreach(float scale in new[] { 1f,1.5f }) {
					string suffix="-"+(int)Math.Round(scale*100)+".png";
					foreach(WindowState windowState in GetStates()) {
						using DictationRig rig=new DictationRig();
						FrmDictation frmDictation=Build(rig,windowState);
						WpfGalleryKit.Render(frmDictation,Path.Combine(folder,"drafts-"+windowState.Name+suffix),scale);
						End(rig,frmDictation);
					}
				}
			});
		}
	}
}
