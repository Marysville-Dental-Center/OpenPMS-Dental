// SCRIBE-7 (docs/specs/scribe-orders-documents-visits.md, section 2): the window of a claim narrative, a referral letter and a visit summary in every state,
// built from the real DocumentDraft over the fake API. Always: each state's layout (nothing cut, nothing over another, nothing outside the window) and
// its buttons, and what clicks and typing do: nothing goes out without its button, nor with aftercare unticked. Opt-in, the gallery:
// OPMS_DOCUMENTS_GALLERY names the folder; each state is drawn off screen at 100% and 150%. Run it alone (WpfGalleryKit.RendersWpf). Nothing is shown on
// the screen, no language model is asked. Fictional patients only.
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
using Claim=OpenPmsDentalBusiness.Claim;

namespace OpenPmsApi.Tests {
	[TestClass]
	public class DocumentDraftWindowGallery {
		public const string VARIABLE_FOLDER="OPMS_DOCUMENTS_GALLERY";
		private const string _usesNarrative="Put in Claim Note|Attach as File";
		private const string _usesSummary="Print|E-mail|Save to Images";

		private sealed class WindowState {
			public string Name="";
			public DocumentKind Kind=DocumentKind.VisitSummary;
			///<summary>The buttons at the foot from the right, those that are off in brackets, and the one at the left.</summary>
			public string Buttons=_usesSummary;
			public string ButtonLeft="Throw Away";
			public Action<DocumentSources> ActionSources=x => { };
			public Action<DocumentDraftOptions> ActionDraft=x => { };
			///<summary>Before the draft is asked for.</summary>
			public Action<Stage> ActionReach=x => x.Press("Write");
			public Action<Stage> ActionShown=x => { };
			public double Width;
		}

		///<summary>One window, and what its buttons did.</summary>
		private sealed class Stage {
			public DictationRig Rig=null!;
			public DocumentDraft Draft=null!;
			public FrmDocumentDraft Frm=null!;
			public string NoteOfClaim="";
			public readonly List<string> ListDone=new List<string>();
			public bool IsUsing=true;

			public T Find<T>(string name) where T:class {
				return (T)Frm.FindName(name);
			}

			public void Press(string text) {
				Assert.IsTrue(Frm.Press(text),"no button "+text);
			}

			public void Click(string name) {
				object control=Find<object>(name);
				((EventHandler?)control.GetType().GetField("Click",BindingFlags.Instance|BindingFlags.NonPublic)!.GetValue(control))?.Invoke(control,EventArgs.Empty);
			}

			public void Tick(string name,bool isTicked) {
				Find<CheckBox>(name).Checked=isTicked;
				Click(name);
			}

			public void SelectCheck(string what) {
				Grid grid=Find<Grid>("gridChecks");
				grid.SetSelected(Draft.GetChecks().FindIndex(x => x.What.StartsWith(what,StringComparison.Ordinal)));
				((EventHandler?)typeof(Grid).GetField("SelectionCommitted",BindingFlags.Instance|BindingFlags.NonPublic)!.GetValue(grid))?.Invoke(grid,EventArgs.Empty);
			}

			public string Message {
				get {
					Label label=Find<Label>("labelMessage");
					return label.Visible ? label.Text : "";
				}
			}

			public void Close() {
				typeof(FrmDocumentDraft).GetMethod("FrmDocumentDraft_FormClosing",BindingFlags.Instance|BindingFlags.NonPublic)!
					.Invoke(Frm,new object?[] { Frm,new System.ComponentModel.CancelEventArgs() });
			}
		}

		private static List<WindowState> GetStates() {
			return new List<WindowState> {
				new WindowState { Name="01-reading",Buttons="[Write]",ButtonLeft="",ActionDraft=x => x.FuncReadSources=y => new DocumentSources(),
					ActionReach=x => { },ActionShown=x => typeof(DocumentDraft).GetProperty("State")!.SetValue(x.Draft,DocumentDraftState.Reading) },
				new WindowState { Name="02-summary-choose",Buttons="Write",ButtonLeft="",ActionReach=x => { } },
				new WindowState { Name="03-narrative-choose",Kind=DocumentKind.ClaimNarrative,Buttons="Write",ButtonLeft="",ActionReach=x => { },
					ActionShown=x => x.Draft.Tick(3,false) },
				new WindowState { Name="04-nothing-completed",Buttons="[Write]",ButtonLeft="",ActionReach=x => { },ActionSources=x => {
					x.Items=x.Items.Skip(3).ToList();
					x.Codes=Array.Empty<DocumentCode>();
				} },
				new WindowState { Name="05-too-long",Kind=DocumentKind.ReferralLetter,Buttons="[Write]",ButtonLeft="",ActionReach=x => { },ActionSources=x => x.Items=
					x.Items.Append(new DocumentSource(DocumentSource.HeadingNotes,"Note of D9999 Everything ever written, tooth 30","Procedure note, 12/8/2026",new string('n',101000))).ToList() },
				new WindowState { Name="06-narrative-writing",Kind=DocumentKind.ClaimNarrative,Buttons="",ButtonLeft="Stop",ActionReach=x => {
					x.Rig.IsHeld=true;
					x.Press("Write");
				} },
				new WindowState { Name="07-narrative",Kind=DocumentKind.ClaimNarrative,Buttons=_usesNarrative,ActionShown=x => x.Find<TextBox>("textDraft").SelectionStart=3 },
				new WindowState { Name="07b-narrative-too-long",Kind=DocumentKind.ClaimNarrative,Buttons="[Put in Claim Note]|Attach as File",
					ActionShown=x => x.Find<TextBox>("textDraft").Text+=" The patient was told of the choices and asked for the crown. The bite was checked." },
				new WindowState { Name="08-narrative-shorter",Kind=DocumentKind.ClaimNarrative,Buttons=_usesNarrative,ActionShown=x => {
					x.Find<TextBox>("textChange").Text="Shorter, two sentences at most";
					x.Click("butWriteAgain");
				} },
				new WindowState { Name="09-narrative-note-has-words",Kind=DocumentKind.ClaimNarrative,Buttons="Add After Them|Replace Them|Go Back",ButtonLeft="",ActionShown=x => {
					x.NoteOfClaim="See the X-ray attached.";
					x.Click("butWriteAgain");
					x.Find<TextBox>("textChange").Text="Shorter";
					x.Click("butWriteAgain");
					x.Press("Put in Claim Note");
				} },
				new WindowState { Name="10-letter",Kind=DocumentKind.ReferralLetter,Buttons="Open Letter|Save to Images",ActionShown=x => {
					TextBox textBox=x.Find<TextBox>("textDraft");
					textBox.SelectionStart=textBox.Text.IndexOf("aches",StringComparison.Ordinal);
				} },
				new WindowState { Name="11-letter-provider-away",Kind=DocumentKind.ReferralLetter,Buttons="Write",ButtonLeft="",ActionReach=x => {
					x.Rig.Fake.DraftRefusal=(503,"provider_unavailable");
					x.Press("Write");
				} },
				new WindowState { Name="12-letter-write-again-failed",Kind=DocumentKind.ReferralLetter,Buttons="Open Letter|Save to Images",ActionShown=x => {
					x.Rig.Fake.DraftRefusal=(422,"draft_unusable");
					x.Click("butWriteAgain");
				} },
				new WindowState { Name="13-summary" },
				new WindowState { Name="14-summary-print-aftercare-unticked",ActionShown=x => x.Press("Print") },
				new WindowState { Name="15-summary-ticked-printed",ActionShown=x => {
					x.Tick("checkAftercare",true);
					x.Press("Print");
				} },
				new WindowState { Name="16-summary-drug-not-in-the-notes",ActionShown=x => {
					x.Find<TextBox>("textAftercare").Text+=" Take acetaminophen 500 mg every 6 hours.";
					x.SelectCheck("acetaminophen");
				} },
				new WindowState { Name="17-summary-aftercare-taken-out",ActionShown=x => x.Click("butTakeOut") },
				new WindowState { Name="18-summary-own-aftercare-choose",Buttons="Write",ButtonLeft="",ActionReach=x => { },ActionSources=x => {
					SetOwn(x);
					x.Codes=x.Codes.Append(new DocumentCode(DocumentKit.CodeFilling,"D2392","Filling, white, two surfaces")).ToList();
				} },
				new WindowState { Name="19-summary-own-aftercare",ActionSources=SetOwn },
				new WindowState { Name="20-summary-kept",ActionShown=x => {
					x.Tick("checkAftercare",true);
					x.Click("butKeep");
				} },
				new WindowState { Name="20b-summary-not-kept-with-a-medicine",ActionShown=x => {
					x.Find<TextBox>("textAftercare").Text+=" Take acetaminophen 500 mg every 6 hours for 3 days, if you may.";
					x.Tick("checkAftercare",true);
					x.Click("butKeep");
				} },
				new WindowState { Name="20c-summary-medicines-not-confirmed",ActionShown=x => {
					x.Find<TextBox>("textAftercare").Text+=" Take acetaminophen 500 mg every 6 hours for 3 days, if you may.";
					x.Tick("checkAftercare",true);
					x.Press("Print");
				} },
				new WindowState { Name="21-summary-marked-asked",Buttons="Go Back|Use It",ButtonLeft="",ActionSources=x => x.Codes=x.Codes.Where(y => y.IsDiagnostic).ToList(),ActionReach=x => {
					x.Rig.Fake.FuncDraft=(y,z) => DocumentKit.Document(new[] { "Was the socket packed?" },DraftKit.Sentence(z,"[patient name], we took out tooth 17.","Extracted under local anesthetic"),
						DraftKit.Sentence(z,"You will not need the tooth beside it either."));
					x.Press("Write");
				},ActionShown=x => x.Press("E-mail") },
				new WindowState { Name="21b-letter-name-taken-out",Kind=DocumentKind.ReferralLetter,Buttons="Open Letter|Save to Images",ActionReach=x => {
					x.Rig.Fake.FuncDraft=(y,z) => DocumentKit.Document(Array.Empty<string>(),DraftKit.Sentence(z,"Thank you for seeing [patient name] about tooth 30. Lisa [patient], who brought the patient, "
						+"says that it hurts since [date].","evaluate #30 for root canal treatment"),DraftKit.Sentence(z,"The tooth was hit in a fall. It has been loose since then."));
					x.Press("Write");
				},ActionShown=x => {
					x.Press("Open Letter");
					x.SelectCheck("The tooth was hit");
				} },
				new WindowState { Name="22-close-with-changes",Buttons="Go Back",ButtonLeft="Close",Kind=DocumentKind.ReferralLetter,ActionShown=x => {
					x.Find<TextBox>("textDraft").Text+=" Thank you.";
					x.Close();
				} },
				new WindowState { Name="23-write-again-with-changes",Buttons="Write Again|Go Back",ButtonLeft="",Kind=DocumentKind.ReferralLetter,ActionShown=x => {
					x.Find<TextBox>("textDraft").Text+=" Thank you.";
					x.Click("butWriteAgain");
				} },
				new WindowState { Name="24-sources-changed",Kind=DocumentKind.ReferralLetter,Buttons="Open Letter|Save to Images",ActionShown=x => x.Draft.Tick(2,false) },
				new WindowState { Name="25-summary-wide",Width=1500 },
				new WindowState { Name="26-narrative-shorter-beside-the-text",Kind=DocumentKind.ClaimNarrative,Buttons=_usesNarrative,ActionDraft=x => x.HasDocumentChange=true,ActionShown=x => {
					x.Find<TextBox>("textChange").Text="Shorter, two sentences at most";
					x.Click("butWriteAgain");
				} },
				new WindowState { Name="27-letter-kinds-taken-out",Kind=DocumentKind.ReferralLetter,Buttons="Open Letter|Save to Images",ActionDraft=x => x.HasPlaceholderKinds=true,ActionReach=x => {
					x.Rig.Fake.FuncDraft=(y,z) => DocumentKit.Document(Array.Empty<string>(),DraftKit.Sentence(z,"Thank you for seeing [patient name], born [birth date], about tooth 30. "
						+"Lisa [patient], the mother, can be reached at [phone].","evaluate #30 for root canal treatment"),
						DraftKit.Sentence(z,"The tooth aches at night and to cold.","aches at night and to cold"));
					x.Press("Write");
				},ActionShown=x => {
					x.Press("Open Letter");
					x.SelectCheck("[birth date]");
				} },
				new WindowState { Name="28-summary-aftercare-withheld",ActionReach=x => {
					x.Rig.Fake.FuncDraft=(y,z) => {
						JsonNode jsonNode=DocumentKit.Answer(new SpeechDraftRequest { Kind="Document",Context=new SpeechDraftContext { DocumentType="PatientSummary" } },z);
						jsonNode["Questions"]=new JsonArray("The general aftercare was left out: a paragraph of it named a medicine the chart text does not have.");
						return jsonNode;
					};
					x.Press("Write");
				} },
				new WindowState { Name="29-narrative-only-asks",Kind=DocumentKind.ClaimNarrative,Buttons=_usesNarrative,ActionReach=x => {
					x.Rig.Fake.FuncDraft=(y,z) => DocumentKit.Document(new[] { "The chart text does not say why the crown was needed. What was found on tooth 14?" });
					x.Press("Write");
				} },
			};
		}

		private static void SetOwn(DocumentSources documentSources) {
			documentSources.AftercareTexts=new[] { new AftercareText(new[] { DocumentKit.CodeExtraction },"Keep the gauze in for 45 minutes.\r\n\r\nNo straw and no smoking until tomorrow. "
				+"Soft food for three days.\r\n\r\nCall us if it still bleeds after two hours.") };
		}

		///<summary>The window of a state, laid out as it opens.</summary>
		private static Stage Build(DictationRig rig,WindowState windowState,double width=0) {
			Stage stage=new Stage { Rig=rig };
			DocumentSources documentSources=DocumentKit.GetSources(windowState.Kind);
			windowState.ActionSources(documentSources);
			stage.Draft=DocumentKit.Open(rig,windowState.Kind,windowState.ActionDraft,documentSources);
			DocumentWindowOptions options=new DocumentWindowOptions(stage.Draft) { PatientName="Jane Sample",
				Where=windowState.Kind==DocumentKind.ClaimNarrative ? "Claim of 12/8/2026 to Example Dental Benefits"
					: windowState.Kind==DocumentKind.ReferralLetter ? "Letter to Morgan Placeholder, DDS, referred 12/8/2026"
					: "What was done, what comes next and how to look after it, for the patient to take home",
				FuncPickCodes=(x,y) => new List<long> { DocumentKit.CodeExtraction },
			};
			DocumentUse Use(string text,string message) {
				return new DocumentUse(text,(x,y) => {
					stage.ListDone.Add(text+": "+x);
					return stage.IsUsing ? DocumentUseResult.Used(message) : DocumentUseResult.NotUsed();
				});
			}
			if(windowState.Kind==DocumentKind.ClaimNarrative) {
				ClaimNoteRoom claimNoteRoom=ClaimNoteRoom.For(new Claim { AttachmentID="" },null,EnumClaimMedType.Dental,new ClaimForm { FontName="Arial",FontSize=9,
					Items=new List<ClaimFormItem> { new ClaimFormItem { FieldName="Remarks",Width=743,Height=30 } } });
				options.ClaimNote=new DocumentClaimNote(claimNoteRoom,() => stage.NoteOfClaim,x => {
					stage.ListDone.Add("Note: "+x);
					stage.NoteOfClaim=x;
					return "";
				});
				options.ListUses.Add(Use("Attach as File",""));
			}
			else if(windowState.Kind==DocumentKind.ReferralLetter) {
				options.ListUses.Add(Use("Open Letter",""));
				options.ListUses.Add(Use("Save to Images","Filed in Images, Letters."));
			}
			else {
				options.ListUses.Add(Use("Print","Sent to the printer, unless you cancelled it there."));
				options.ListUses.Add(Use("E-mail","The e-mail window has it: sent, or saved there as you chose."));
				options.ListUses.Add(Use("Save to Images","Filed in Images, Letters."));
			}
			stage.Frm=new FrmDocumentDraft(options);
			if(windowState.Width>0 || width>0) {
				stage.Frm.Width=Math.Max(windowState.Width,width);
			}
			WpfGalleryKit.RaiseLoad(stage.Frm);
			WpfGalleryKit.LayOut(stage.Frm);
			windowState.ActionReach(stage);
			WpfGalleryKit.LayOut(stage.Frm);
			windowState.ActionShown(stage);
			typeof(FrmDocumentDraft).GetMethod("Draw",BindingFlags.Instance|BindingFlags.NonPublic)!.Invoke(stage.Frm,null);
			WpfGalleryKit.LayOut(stage.Frm);
			return stage;
		}

		private static void End(Stage stage) {
			stage.Rig.IsHeld=false;
			stage.Rig.RunBackground();
			stage.Frm.CloseNow();
			Assert.IsTrue(stage.Rig.Fake.ListJobs.All(x => x.State=="Accepted" || x.State=="Discarded"),"every job is closed with the window");
		}

		private static string GetButtons(Stage stage) {
			return string.Join("|",new[] { "butFirst","butSecond","butThird" }.Select(x => stage.Find<Button>(x)).Where(x => x.Visible)
				.Select(x => x.IsEnabled ? x.Text : "["+x.Text+"]"));
		}

		private static void Run(string name,Action<Stage> action) {
			WpfGalleryKit.RunSta(() => {
				using DictationRig rig=new DictationRig();
				Stage stage=Build(rig,GetStates().Single(x => x.Name==name));
				action(stage);
				End(stage);
			});
		}

		[TestMethod]
		public void EveryState_IsLaidOutWhole_WithItsButtons() {
			WpfGalleryKit.RunSta(() => {
				List<string> listProblems=new List<string>();
				foreach(WindowState windowState in GetStates()) {
					using DictationRig rig=new DictationRig();
					Stage stage=Build(rig,windowState);
					listProblems.AddRange(WpfGalleryKit.Audit(stage.Frm).Select(x => windowState.Name+": "+x));
					if(GetButtons(stage)!=windowState.Buttons) {
						listProblems.Add(windowState.Name+": the buttons are "+GetButtons(stage));
					}
					Button butLeft=stage.Find<Button>("butLeft");
					if((butLeft.Visible ? butLeft.Text : "")!=windowState.ButtonLeft) {
						listProblems.Add(windowState.Name+": the button at the left is "+(butLeft.Visible ? butLeft.Text : "none"));
					}
					End(stage);
				}
				FrmAftercareKeep frmAftercareKeep=BuildKeep();
				listProblems.AddRange(WpfGalleryKit.Audit(frmAftercareKeep).Select(x => "keep: "+x));
				Assert.AreEqual(0,listProblems.Count,string.Join("\n",listProblems));
			});
		}

		private static FrmAftercareKeep BuildKeep() {
			FrmAftercareKeep frmAftercareKeep=new FrmAftercareKeep(DocumentKit.GetSources(DocumentKind.VisitSummary).Codes);
			WpfGalleryKit.RaiseLoad(frmAftercareKeep);
			WpfGalleryKit.LayOut(frmAftercareKeep);
			return frmAftercareKeep;
		}

		[TestMethod]
		public void Keep_TicksWhatNeedsLookingAfter() {
			WpfGalleryKit.RunSta(() => CollectionAssert.AreEqual(new[] { DocumentKit.CodeExtraction },BuildKeep().ListCodeNums));
		}

		[TestMethod]
		public void NothingGoesOut_WithoutItsButton_NorWithAftercareUnticked() {
			Run("13-summary",stage => {
				Assert.AreEqual(0,stage.ListDone.Count,"opened and written: nothing happened");
				foreach(string text in new[] { "Print","E-mail","Save to Images" }) {
					stage.Press(text);
					Assert.AreEqual(DocumentDraftTexts.AftercareUnticked,stage.Message,text);
				}
				stage.Find<TextBox>("textAftercare").Text+=" Take acetaminophen 500 mg.";
				stage.Tick("checkAftercare",true);
				stage.Press("Print");
				Assert.AreEqual(DocumentDraftTexts.GetDrugsLeft(2),stage.Message);
				Assert.IsFalse(stage.Find<Button>("butConfirm").IsEnabled,"nothing is selected");
				stage.SelectCheck("acetaminophen");
				stage.Click("butConfirm");
				stage.SelectCheck("500 mg");
				stage.Click("butConfirm");
				Assert.AreEqual(0,stage.ListDone.Count);
				stage.Press("Print");
				string text2=stage.ListDone.Single();
				StringAssert.StartsWith(text2,"Print: Jane, today we took out tooth 17.");
				StringAssert.EndsWith(text2,"\r\n\r\nAftercare\r\nBite on the gauze for 30 to 45 minutes. Do not rinse, spit hard, smoke or drink through a straw for 24 hours.\r\n\r\n"
					+"Eat soft food for a few days. From tomorrow, rinse gently with warm salt water after meals.\r\n\r\nCall us at (555)555-0142 if the bleeding does not stop, "
					+"the pain gets worse after the third day, or you have a fever. Take acetaminophen 500 mg.");
				Assert.AreEqual("Accepted",stage.Rig.Fake.ListJobs.Single().State);
				stage.Press("Save to Images");
				Assert.AreEqual(2,stage.ListDone.Count,"it may go to more than one place");
			});
		}

		[TestMethod]
		public void TheNarrative_GoesIntoTheNote_WithinItsLength_AndKeepsTheWordsThere() {
			Run("07b-narrative-too-long",stage => {
				StringAssert.Contains(stage.Find<Label>("labelLength").Text,"of 400 characters: too long");
				Assert.IsFalse(stage.Frm.Press("Put in Claim Note"));
				stage.Find<TextBox>("textDraft").Text="Cusp\r\n\r\nbroke.";
				Assert.AreEqual("11 of 400 characters",stage.Find<Label>("labelLength").Text,"counted as the note will have it");
				stage.NoteOfClaim="See X-ray.";
				stage.Press("Put in Claim Note");
				stage.Press("Go Back");
				Assert.AreEqual(0,stage.ListDone.Count);
				stage.Press("Put in Claim Note");
				stage.Press("Add After Them");
				Assert.AreEqual("Note: See X-ray. Cusp broke.",stage.ListDone.Single());
				Assert.AreEqual("Accepted",stage.Rig.Fake.ListJobs.Single().State,"used, and the window closed");
			});
			Run("08-narrative-shorter",stage => {
				stage.NoteOfClaim=new string('x',390);
				stage.Press("Put in Claim Note");
				StringAssert.Contains(stage.Message,"characters too long");
				Assert.IsFalse(stage.Frm.Press("Add After Them"));
				stage.Press("Replace Them");
				StringAssert.StartsWith(stage.NoteOfClaim,"Jane Sample's tooth 14 lost");
			});
		}

		///<summary>Edit Claim asks HasUnusedText before it saves: a text that was copied, or put somewhere else, does not hold the claim up.</summary>
		[TestMethod]
		public void ATextThatWasUsed_IsUnusedAgainOnlyOnceItDiffers() {
			Run("08-narrative-shorter",stage => {
				Assert.IsTrue(stage.Frm.HasUnusedText);
				stage.Press("Attach as File");//as Copy Text: the window stays
				Assert.IsFalse(stage.Frm.HasUnusedText);
				stage.Find<TextBox>("textDraft").Text+=" The bite was checked.";
				Assert.IsTrue(stage.Frm.HasUnusedText);
				stage.Press("Attach as File");
				Assert.IsFalse(stage.Frm.HasUnusedText);
			});
		}

		[TestMethod]
		public void ALetterCancelled_StaysInTheWindow_AndClosingWithChangesAsks() {
			Run("10-letter",stage => {
				stage.IsUsing=false;
				stage.Press("Open Letter");
				Assert.AreEqual("Ready",stage.Rig.Fake.ListJobs.Single().State);
				Assert.IsTrue(stage.Find<TextBox>("textDraft").Visible);
				StringAssert.Contains(stage.Find<TextBox>("textSources").SelectedText,"aches at night");
				stage.Find<TextBox>("textDraft").Text+=" Thank you.";
				stage.Close();
				Assert.AreEqual(DocumentDraftTexts.AskChanges,stage.Message);
				stage.Press("Go Back");
				stage.IsUsing=true;
				stage.Press("Open Letter");
				Assert.IsFalse(stage.Draft.HasUnusedCorrections,"it went somewhere: closing does not ask");
			});
		}

		[TestMethod]
		public void MarkedParagraphs_AreAskedAboutOnce() {
			Run("21-summary-marked-asked",stage => {
				Assert.AreEqual(DocumentDraftTexts.GetAskOnUse(1),stage.Message);
				Assert.AreEqual(0,stage.ListDone.Count);
				stage.Press("Use It");
				StringAssert.StartsWith(stage.ListDone.Single(),"E-mail: Jane, we took out tooth 17.");
				stage.Press("Print");
				Assert.AreEqual(2,stage.ListDone.Count);
			});
		}

		///<summary>A blank is refused, a sentence not found is confirmed one by one; the title names the visit.</summary>
		[TestMethod]
		public void ABlank_IsRefused_AndASentenceIsConfirmed() {
			Run("21b-letter-name-taken-out",stage => {
				Assert.AreEqual(DocumentDraftTexts.GetBlankLeft("[patient]"),stage.Message);
				Assert.AreEqual(0,stage.ListDone.Count);
				Assert.IsTrue(stage.Find<Button>("butConfirm").IsEnabled);
				stage.Click("butConfirm");
				Assert.IsFalse(stage.Draft.GetChecks().Any(x => x.What.StartsWith("The tooth was hit",StringComparison.Ordinal)));
				stage.SelectCheck("[patient]");
				Assert.IsFalse(stage.Find<Button>("butConfirm").IsEnabled,"a blank is written in or taken out");
				TextBox textBox=stage.Find<TextBox>("textDraft");
				textBox.Text=textBox.Text.Replace("Lisa [patient], who","The mother, who",StringComparison.Ordinal).Replace(" since [date]","",StringComparison.Ordinal);
				stage.Press("Open Letter");
				Assert.AreEqual(DocumentDraftTexts.GetAskOnUse(1),stage.Message);
				stage.Press("Use It");
				StringAssert.Contains(stage.ListDone.Single(),"seeing Jane Sample about tooth 30. The mother, who brought");
			});
			Run("13-summary",stage => Assert.AreEqual("Visit Summary, "+DocumentKit.DateVisit.ToString("d",System.Globalization.CultureInfo.CurrentCulture)+" - Jane Sample",stage.Frm.Text));
		}

		[TestMethod]
		public void AClickOnTheUseColumn_TicksASource() {
			Run("03-narrative-choose",stage => {
				Grid grid=stage.Find<Grid>("gridSources");
				CollectionAssert.AreEqual(new[] { "X","X","X","" },grid.ListGridRows.Select(x => x.Cells[0].Text).ToList());
				typeof(FrmDocumentDraft).GetMethod("ToggleSource",BindingFlags.Instance|BindingFlags.NonPublic)!.Invoke(stage.Frm,new object[] { 0 });
				Assert.AreEqual("",grid.ListGridRows[0].Cells[0].Text);
				Assert.IsFalse(stage.Find<TextBox>("textSources").Text.Contains("D2740",StringComparison.Ordinal),"the text shows what will be sent");
			});
		}

		[TestMethod]
		public void Gallery_Documents_At100And150() {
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
						Stage stage=Build(rig,windowState);
						WpfGalleryKit.Render(stage.Frm,Path.Combine(folder,"document-"+windowState.Name+suffix),scale);
						End(stage);
					}
					WpfGalleryKit.Render(BuildKeep(),Path.Combine(folder,"document-26-use-this-next-time"+suffix),scale);
				}
			});
		}
	}
}
