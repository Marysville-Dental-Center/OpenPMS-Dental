// SCRIBE-4b and SCRIBE-6 (docs/port-notes/SCRIBE-4b.md): the Dictation window of a dictation that becomes lines, in every state it has of its own, built from the real flow and
// draft over the fake API. Always: each state's layout (nothing cut, nothing over another, nothing outside the window) and its buttons, and what they do. Opt-in, the gallery:
// OPMS_LISTS_GALLERY names the folder; each state is drawn off screen at 100% and 150%. Run it alone (WpfGalleryKit.RendersWpf). Nothing is shown on the screen, no microphone is
// opened, no language model is asked. Fictional patients only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json.Nodes;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDental;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.Speech;
using WpfControls.UI;

namespace OpenPmsApi.Tests {
	[TestClass]
	public class ListDictationWindowGallery {
		public const string VARIABLE_FOLDER="OPMS_LISTS_GALLERY";
		private const string SAID="Plan MO composite on three, priority one. Crown on fourteen, zirconia. Completed the occlusal filling on nineteen, two carpules of lidocaine with epi.";

		private sealed class WindowState {
			public string Name="";
			public string Buttons="Add as Dictated|Dictate Again|Play";
			public string ButtonLeft="Throw Away";
			public DictationPlaceKind Kind=DictationPlaceKind.Treatment;
			public bool AreDraftsOn=true;
			public bool IsRecording;
			public Action<DictationRig> ActionBefore=x => { };
			public Action<FrmDictation>? ActionShown;
		}

		private static JsonNode Answer(SpeechDraftRequest speechDraftRequest,string transcript) {
			return new JsonObject { ["Items"]=new JsonArray(new JsonObject { ["Kind"]="PlannedTreatment",["ToothNum"]="14",["CodeNum"]=201 }),["Questions"]=new JsonArray() };
		}

		private static List<WindowState> GetStates() {
			return new List<WindowState> {
				new WindowState { Name="treatment-recording",Buttons="Stop and Send|Pause",ButtonLeft="Cancel",IsRecording=true },
				new WindowState { Name="treatment-recording-drafts-off",Buttons="Stop and Send|Pause",ButtonLeft="Cancel",IsRecording=true,AreDraftsOn=false },
				new WindowState { Name="treatment-writing",ActionBefore=x => x.IsHeld=true },
				new WindowState { Name="treatment-ready",Buttons="Add to List|Dictate Again|Play" },
				new WindowState { Name="treatment-with-changes",Buttons="Add to List|Go Back",ButtonLeft="",ActionShown=x => {
					Find<TextBox>(x,"textTranscript").Text+=" Shade A2.";
					x.Press("Add to List");
				} },
				new WindowState { Name="treatment-provider-away",ActionBefore=x => x.Fake.DraftRefusal=(503,"provider_unavailable") },
				new WindowState { Name="treatment-nothing-found",ActionBefore=x => x.Fake.FuncDraft=(y,z) => new JsonObject { ["Items"]=new JsonArray(),["Questions"]=new JsonArray("Which tooth?") } },
				new WindowState { Name="treatment-drafts-off",AreDraftsOn=false },
				new WindowState { Name="treatment-no-note",AreDraftsOn=false,ActionShown=x => x.Press("Add as Dictated") },
				new WindowState { Name="next-steps-writing",Kind=DictationPlaceKind.NextSteps,ActionBefore=x => x.IsHeld=true },
			};
		}

		private static T Find<T>(FrmDictation frmDictation,string name) where T:class {
			return (T)frmDictation.FindName(name);
		}

		private static FrmDictation Build(DictationRig rig,WindowState windowState,Action<DictationWindowOptions>? actionOptions=null) {
			rig.Fake.FuncDraft=Answer;
			rig.Fake.AreDraftsOn=windowState.AreDraftsOn;
			DictationJobFlow flow=rig.MakeFlow(new DictationTarget(windowState.Kind,DictationRig.PatNum,0),SpeechSetup.ForTests(rig.MakeFolder(),areDraftsOn:windowState.AreDraftsOn));
			PracticeSetupForLists practice=new PracticeSetupForLists();
			bool isHeld=false;
			flow.Changed+=() => rig.IsHeld|=isHeld && flow.State==DictationFlowState.Ready;//before the draft hears of it: the job is read, and the draft it leads to is not made yet
			DictationListDraft dictationListDraft=new DictationListDraft(flow,new DictationListDraftOptions(rig.Client,windowState.AreDraftsOn) {
				FuncRequest=practice.GetRequest,ActionBackground=rig.InBackground,ActionInvoke=rig.OnUi,ActionLog=rig.ListLog.Add });
			flow.ProvNum=4;
			flow.Start("");
			if(!windowState.IsRecording) {
				flow.StopAndSend();
				rig.Fake.Transcribe(flow.Job!.JobNum,SAID);
				windowState.ActionBefore(rig);
				rig.Clock.Advance(DictationJobFlow.PollStreamUp);
				isHeld=rig.IsHeld;
				rig.IsHeld=false;
				flow.Tick();
			}
			string where=DictationTexts.GetWhere(windowState.Kind,"","",DateTime.MinValue,System.Globalization.CultureInfo.InvariantCulture)
				+(windowState.AreDraftsOn ? "" : ": "+DictationListKinds.OnlyText);
			DictationWindowOptions options=new DictationWindowOptions(flow) {
				PatientName="Jane Sample",Where=where,ListDraft=dictationListDraft,FuncAddToNote=x => DictationListKinds.NoVisitNote,
				ListSpeakers=new List<KeyValuePair<long,string>> { new KeyValuePair<long,string>(4,"Robin Specimen, DMD") },
			};
			actionOptions?.Invoke(options);
			FrmDictation frmDictation=new FrmDictation(options);
			WpfGalleryKit.RaiseLoad(frmDictation);
			WpfGalleryKit.LayOut(frmDictation);
			windowState.ActionShown?.Invoke(frmDictation);
			frmDictation.RefreshSpeaker();
			WpfGalleryKit.LayOut(frmDictation);
			return frmDictation;
		}

		///<summary>The lists of a practice with one code.</summary>
		private sealed class PracticeSetupForLists {
			public DictationDraftRequest GetRequest(DictationTarget dictationTarget) {
				OpenPmsDentalBusiness.Speech.Charting.PracticeCodes practiceCodes=new OpenPmsDentalBusiness.Speech.Charting.PracticeCodes();
				practiceCodes.ListProcedureCodes.Add(new ProcedureCode { CodeNum=201,ProcCode="Z201",TreatArea=TreatmentArea.Tooth });
				TreatmentDraftLists lists=TreatmentDraftLists.Create(practiceCodes,Array.Empty<Def>(),Array.Empty<Def>(),"",ToothNumberingNomenclature.Universal);
				return dictationTarget.Kind==DictationPlaceKind.Treatment ? DictationDraftRequest.ForTreatment(lists)
					: DictationDraftRequest.ForOrders(DictationListKinds.GetJobKind(dictationTarget.Kind,0),ToothNumberingNomenclature.Universal,lists);
			}
		}

		private static void End(DictationRig rig,FrmDictation frmDictation) {
			rig.IsHeld=false;
			rig.QueueHeld.Clear();
			frmDictation.CloseNow();
			frmDictation.Flow.Dispose();
		}

		[TestMethod]
		public void EveryState_IsLaidOutWhole_WithItsButtons() {
			WpfGalleryKit.RunSta(() => {
				List<string> listProblems=new List<string>();
				foreach(WindowState windowState in GetStates()) {
					using DictationRig rig=new DictationRig();
					FrmDictation frmDictation=Build(rig,windowState);
					listProblems.AddRange(WpfGalleryKit.Audit(frmDictation).Select(x => windowState.Name+": "+x));
					string buttons=string.Join("|",new[] { "butFirst","butSecond","butThird" }.Select(x => Find<Button>(frmDictation,x)).Where(x => x.Visible).Select(x => x.Text));
					Button butLeft=Find<Button>(frmDictation,"butLeft");
					if(buttons!=windowState.Buttons || (butLeft.Visible ? butLeft.Text : "")!=windowState.ButtonLeft) {
						listProblems.Add(windowState.Name+": the buttons are "+buttons+" and "+(butLeft.Visible ? butLeft.Text : "none"));
					}
					Assert.IsFalse(Find<ComboBox>(frmDictation,"comboShow").Visible,"No Summary or template of it.");
					End(rig,frmDictation);
				}
				Assert.AreEqual(0,listProblems.Count,string.Join("\n",listProblems));
			});
		}

		///<summary>Add to List takes the lines; with the text corrected it asks first, since the lines do not have the changes.</summary>
		[TestMethod]
		public void AddToList_AsksWhenTheTextWasCorrected() {
			WpfGalleryKit.RunSta(() => {
				using DictationRig rig=new DictationRig();
				int countAdded=0;
				FrmDictation frmDictation=Build(rig,GetStates().Single(x => x.Name=="treatment-ready"),x => x.FuncAddLines=() => {
					countAdded++;
					return "Finish \"Edit Payment\" first.";
				});
				Assert.IsTrue(frmDictation.Press("Add to List"));
				Assert.AreEqual(1,countAdded);
				Assert.AreEqual("Finish \"Edit Payment\" first.",Find<Label>(frmDictation,"labelProblem").Text);
				Find<TextBox>(frmDictation,"textTranscript").Text+=" Shade A2.";
				Assert.IsTrue(frmDictation.HasCorrectedText);
				frmDictation.Press("Add to List");
				Assert.AreEqual(1,countAdded);
				Assert.AreEqual(DictationListKinds.AskWithoutChanges,Find<Label>(frmDictation,"labelStatus").Text);
				frmDictation.Press("Go Back");
				frmDictation.Press("Add to List");
				frmDictation.Press("Add to List");
				Assert.AreEqual(2,countAdded);
				End(rig,frmDictation);
			});
		}

		[TestMethod]
		public void Gallery_DictationThatBecomesLines_At100And150() {
			string? folder=Environment.GetEnvironmentVariable(VARIABLE_FOLDER);
			if(string.IsNullOrEmpty(folder)) {
				Assert.Inconclusive("Opt-in: "+VARIABLE_FOLDER+" names the folder for the pictures.");
			}
			Directory.CreateDirectory(folder);
			WpfGalleryKit.RunSta(() => {
				if(!WpfGalleryKit.RendersWpf()) {
					Assert.Inconclusive("WPF draws nothing in this session.");
				}
				foreach(WindowState windowState in GetStates()) {
					foreach((float scale,string suffix) in new[] { (1f,"-100.png"),(1.5f,"-150.png") }) {
						using DictationRig rig=new DictationRig();
						FrmDictation frmDictation=Build(rig,windowState);
						WpfGalleryKit.Render(frmDictation,Path.Combine(folder,"window-"+windowState.Name+suffix),scale);
						End(rig,frmDictation);
					}
				}
			});
		}
	}
}
