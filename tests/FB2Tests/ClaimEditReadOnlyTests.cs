// FB-2d-1 part C (docs/specs/fb2d-windows-beside-the-program.md, 3.2): Edit Claim opened while someone else has the claim, on the scratch
// database (Fb2Db). The window is shown invisibly so its own Load runs. Read-only: every control that writes is disabled (a walk of the
// controls), only the tabs, Preview, Print and the band stay usable, and the band names who has the claim. When the other person gives it
// back, the band offers Edit now. Alone, the window is editable and holds the lock, and closing it gives the lock back. The gallery
// (OPMS_CLAIM_LOCK_GALLERY names the folder): the read-only window and the Edit now band with a claim's data, at 100%. Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Windows.Forms;
using CodeBase;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDental;
using OpenPmsDentalBusiness;
using UnitTestsCore;

namespace FB2Tests {
	[TestClass]
	public class ClaimEditReadOnlyTests {
		private const BindingFlags FLAGS=BindingFlags.Instance|BindingFlags.NonPublic|BindingFlags.Public;
		public const string VARIABLE_GALLERY="OPMS_CLAIM_LOCK_GALLERY";
		private const string COMPUTER_OTHER="FRONT-2";
		///<summary>The controls a read-only Edit Claim leaves usable: the tabs (their pages' controls are disabled), Preview, Print, and the band.</summary>
		private static readonly string[] _arrayUsable={ "tabControlMain","butPreview","butPrint","panelLockBand","labelLockBand","butLockEditNow","butLockRelease" };
		internal static EnumPermType[] ArrayPerms => _arrayPerms;
		private static readonly EnumPermType[] _arrayPerms={ EnumPermType.ClaimView,EnumPermType.ClaimSentEdit,EnumPermType.InsPayCreate,
			EnumPermType.InsPayEdit,EnumPermType.ClaimDelete,EnumPermType.ClaimProcReceivedEdit };
		private bool _isUnitTestBefore;

		[TestInitialize]
		public void Init() {
			Fb2Db.Begin();
			_isUnitTestBefore=ODBuild.IsUnitTest;
			ODBuild.IsUnitTest=true;
		}

		[TestCleanup]
		public void Cleanup() {
			ODBuild.IsUnitTest=_isUnitTestBefore;
			FormOpenDental.PatNumCur=0;
		}

		#region Helpers
		internal class ClaimSample {
			public Claim Claim=null!;
			public Patient Patient=null!;
			public Family Family=null!;
		}

		internal static ClaimSample NewClaim() {
			Patient patient=PatientT.CreatePatientWithInsurance(lName:"Sampleton",fName:"Claim"+Guid.NewGuid().ToString("N").Substring(0,5));
			List<PatPlan> listPatPlans=PatPlans.Refresh(patient.PatNum);
			InsSub insSub=InsSubs.GetOne(listPatPlans[0].InsSubNum);
			List<Procedure> listProcedures=new List<Procedure> {
				ProcedureT.CreateProcedure(patient,"D0120",ProcStat.C,"",62,procDate:DateTime.Today.AddDays(-7)),
				ProcedureT.CreateProcedure(patient,"D1110",ProcStat.C,"",112,procDate:DateTime.Today.AddDays(-7)),
			};
			Claim claim=new Claim {
				PatNum=patient.PatNum,PlanNum=insSub.PlanNum,InsSubNum=insSub.InsSubNum,PatRelat=Relat.Self,ClaimType="P",ClaimStatus="W",
				DateService=listProcedures[0].ProcDate,ProvTreat=listProcedures[0].ProvNum,ProvBill=listProcedures[0].ProvNum,
				ClaimFee=listProcedures.Sum(x => x.ProcFee),ClaimForm=PrefC.GetLong(PrefName.DefaultClaimForm),
			};
			Claims.Insert(claim);
			for(int i=0;i<listProcedures.Count;i++) {
				ClaimProcs.Insert(new ClaimProc {
					ClaimNum=claim.ClaimNum,ProcNum=listProcedures[i].ProcNum,PatNum=patient.PatNum,PlanNum=insSub.PlanNum,InsSubNum=insSub.InsSubNum,
					ProvNum=listProcedures[i].ProvNum,Status=ClaimProcStatus.NotReceived,FeeBilled=listProcedures[i].ProcFee,
					InsPayEst=Math.Round(listProcedures[i].ProcFee*0.8,2),AllowedOverride=-1,CopayAmt=-1,PaidOtherIns=-1,
					BaseEst=listProcedures[i].ProcFee*0.8,ProcDate=listProcedures[i].ProcDate,DateCP=listProcedures[i].ProcDate,
					CodeSent=ProcedureCodes.GetStringProcCode(listProcedures[i].CodeNum),LineNumber=(byte)(i+1),
				});
			}
			return new ClaimSample { Claim=Claims.GetClaim(claim.ClaimNum),Patient=patient,Family=Patients.GetFamily(patient.PatNum) };
		}

		///<summary>Edit Claim shown invisibly (its own Load runs, its handles exist), never seen.</summary>
		internal static FormClaimEdit Open(ClaimSample claimSample) {
			FormOpenDental.PatNumCur=claimSample.Patient.PatNum;
			FormClaimEdit formClaimEdit=new FormClaimEdit(Claims.GetClaim(claimSample.Claim.ClaimNum),claimSample.Patient,claimSample.Family);
			formClaimEdit.IsNew=false;
			formClaimEdit.StartPosition=FormStartPosition.Manual;
			formClaimEdit.ShowInTaskbar=false;
			formClaimEdit.Opacity=0;
			formClaimEdit.Show();
			Settle();
			return formClaimEdit;
		}

		private static void Settle() {
			for(int i=0;i<5;i++) {
				Application.DoEvents();
			}
		}

		private static IEnumerable<Control> Walk(Control control) {
			foreach(Control controlChild in control.Controls) {
				yield return controlChild;
				foreach(Control controlGrandchild in Walk(controlChild)) {
					yield return controlGrandchild;
				}
			}
		}

		private static Control? Find(Form form,string name) {
			return Walk(form).FirstOrDefault(x => x.Name==name);
		}

		///<summary>Another user takes the claim at another computer, as if their Edit Claim were open.</summary>
		private static Userod TakeByOther(long claimNum) {
			Userod userodOther=Fb2Db.LogInWith(_arrayPerms);
			Assert.IsNull(RecordLocks.TryTake(RecordLocks.TYPE_CLAIM,claimNum,userodOther.UserNum,COMPUTER_OTHER,5));
			return userodOther;
		}

		internal static void CloseQuietly(FormClaimEdit formClaimEdit) {
			typeof(FormClaimEdit).GetField("_isClosingWithoutQuestion",FLAGS)!.SetValue(formClaimEdit,true);
			formClaimEdit.Close();
			formClaimEdit.Dispose();
		}
		#endregion Helpers

		[TestMethod]
		public void HeldByAnother_ReadOnly_EveryWritingControlDisabled_BandNamesTheHolder() {
			ClaimSample claimSample=NewClaim();
			Userod userodOther=TakeByOther(claimSample.Claim.ClaimNum);
			Userod userodMe=Fb2Db.LogInWith(_arrayPerms);
			FormClaimEdit formClaimEdit=Open(claimSample);
			try {
				Assert.IsTrue((bool)typeof(FormClaimEdit).GetField("_isLockReadOnly",FLAGS)!.GetValue(formClaimEdit)!,"Read-only.");
				List<string> listEnabled=new List<string>();
				foreach(Control control in Walk(formClaimEdit.PanelClient??(Control)formClaimEdit)) {
					if(control.Controls.Count>0 && !(control is UserControl) && !(control is OpenPmsDental.UI.GridOD)) {
						continue;//a container: its own controls are checked
					}
					if(control is System.Windows.Forms.Label || control is TabPage || _arrayUsable.Contains(control.Name)) {
						continue;
					}
					if(control.Enabled) {
						listEnabled.Add(control.Name+" ("+control.GetType().Name+")");
					}
				}
				Assert.AreEqual(0,listEnabled.Count,"Usable while someone else has the claim: "+string.Join(", ",listEnabled));
				Assert.IsTrue(Find(formClaimEdit,"butPreview")!.Enabled,"Preview stays.");
				Assert.IsTrue(Find(formClaimEdit,"butPrint")!.Enabled,"Print stays.");
				Assert.IsTrue(Find(formClaimEdit,"tabControlMain")!.Enabled,"The tabs can be read.");
				Control labelBand=Find(formClaimEdit,"labelLockBand")!;
				Assert.IsTrue(labelBand.Visible);
				StringAssert.StartsWith(labelBand.Text,"Being edited by "+userodOther.UserName+" on "+COMPUTER_OTHER+" since ");
				Assert.IsFalse(Find(formClaimEdit,"butLockEditNow")!.Visible,"Edit now waits until it is given back.");
				Assert.IsFalse(Find(formClaimEdit,"butLockRelease")!.Visible,"Release is for Security Admin only.");
				Assert.IsFalse(Find(formClaimEdit,"label20")!.Visible,"The band takes the payment note's place.");
				Assert.IsFalse(formClaimEdit.HasUnsavedChanges(),"Nothing to lose: closing does not ask.");
				Assert.AreEqual(userodOther.UserNum,RecordLocks.GetHolder(RecordLocks.TYPE_CLAIM,claimSample.Claim.ClaimNum,5)!.UserNum,
					"The other person keeps the claim.");
				//The other person closes it: at the next minute the band offers Edit now.
				RecordLocks.Release(RecordLocks.TYPE_CLAIM,claimSample.Claim.ClaimNum,userodOther.UserNum,COMPUTER_OTHER);
				typeof(FormClaimEdit).GetMethod("Lock_TimerTick",FLAGS)!.Invoke(formClaimEdit,new object?[] { null,EventArgs.Empty });
				Assert.AreEqual(userodOther.UserName+" closed the claim.",labelBand.Text);
				Assert.IsTrue(Find(formClaimEdit,"butLockEditNow")!.Visible);
				Assert.IsTrue(Find(formClaimEdit,"butLockEditNow")!.Enabled);
				Assert.IsNull(RecordLocks.GetHolder(RecordLocks.TYPE_CLAIM,claimSample.Claim.ClaimNum,5),"Edit now never takes it by itself.");
				Assert.AreNotEqual(userodOther.UserNum,userodMe.UserNum);
			}
			finally {
				CloseQuietly(formClaimEdit);
			}
		}

		///<summary>Shows the window, refuses its save with these words, and returns what staff read; the window is closed at the end. On a thread of its own, as the
		///program's: from any other the message box opens on another thread, where nobody answers it.</summary>
		private static List<string> Refuse(ClaimSample claimSample,bool isDeleted,bool isNew,out bool isClosed,out DialogResult dialogResult) {
			List<string> listMessages=new List<string>();
			bool isWindowClosed=false;
			DialogResult dialogResultWindow=DialogResult.None;
			StaRunner.Run(() => {
				FormClaimEdit formClaimEdit=Open(claimSample);
				formClaimEdit.IsNew=isNew;
				if(isDeleted) {
					ClaimL.DeleteClaimHelper(Claims.GetClaim(claimSample.Claim.ClaimNum));
				}
				ODBuild.IsUnitTest=false;//the real message boxes
				using System.Windows.Forms.Timer timer=new System.Windows.Forms.Timer { Interval=50 };
				timer.Tick+=(sender,e) => {
					FormUiMessageBox? formUiMessageBox=Application.OpenForms.OfType<FormUiMessageBox>().LastOrDefault();
					if(formUiMessageBox!=null) {
						listMessages.Add(formUiMessageBox.AccessibleDescription??"");
						formUiMessageBox.Controls.OfType<System.Windows.Forms.Button>().First().PerformClick();
					}
				};
				timer.Start();
				try {
					typeof(FormClaimEdit).GetMethod("ShowRefusal",FLAGS)!.Invoke(formClaimEdit,new object[] { "Not found" });
					Settle();
					isWindowClosed=formClaimEdit.IsDisposed || !formClaimEdit.Visible;
					dialogResultWindow=formClaimEdit.DialogResult;
				}
				finally {
					timer.Stop();
					ODBuild.IsUnitTest=true;
					CloseQuietly(formClaimEdit);
				}
			});
			isClosed=isWindowClosed;
			dialogResult=dialogResultWindow;
			return listMessages;
		}

		///<summary>A save of a claim that somebody else deleted meanwhile said only "Not found", and the window stayed open on a claim that is gone.</summary>
		[TestMethod]
		[DataRow(false,DialogResult.OK)]//as after Delete: what is behind the window is filled again
		[DataRow(true,DialogResult.Cancel)]
		public void DeletedByAnother_TheSaveSaysSo_AndTheWindowCloses(bool isNew,DialogResult dialogResultExpected) {
			ClaimSample claimSample=NewClaim();
			Fb2Db.LogInWith(_arrayPerms);
			List<string> listMessages=Refuse(claimSample,isDeleted:true,isNew,out bool isClosed,out DialogResult dialogResult);
			CollectionAssert.AreEqual(new[] { "Somebody else deleted this claim while this window was open. Nothing was saved, and the window closes." },listMessages);
			Assert.IsTrue(isClosed);
			Assert.AreEqual(dialogResultExpected,dialogResult);
		}

		[TestMethod]
		public void RefusedForAnotherReason_TheReasonIsShown_AndTheWindowStays() {
			ClaimSample claimSample=NewClaim();
			Fb2Db.LogInWith(_arrayPerms);
			CollectionAssert.AreEqual(new[] { "Not found" },Refuse(claimSample,isDeleted:false,isNew:false,out bool isClosed,out DialogResult _));
			Assert.IsFalse(isClosed);
		}

		[TestMethod]
		public void HeldByAnother_SecurityAdmin_SeesRelease() {
			ClaimSample claimSample=NewClaim();
			TakeByOther(claimSample.Claim.ClaimNum);
			Fb2Db.LogInWith(_arrayPerms.Append(EnumPermType.SecurityAdmin).ToArray());
			FormClaimEdit formClaimEdit=Open(claimSample);
			try {
				Assert.IsTrue(Find(formClaimEdit,"butLockRelease")!.Visible);
				Assert.IsTrue(Find(formClaimEdit,"butLockRelease")!.Enabled);
			}
			finally {
				CloseQuietly(formClaimEdit);
			}
		}

		[TestMethod]
		public void Alone_Editable_HoldsTheLock_ClosingGivesItBack() {
			ClaimSample claimSample=NewClaim();
			Userod userodMe=Fb2Db.LogInWith(_arrayPerms);
			FormClaimEdit formClaimEdit=Open(claimSample);
			try {
				Assert.IsFalse((bool)typeof(FormClaimEdit).GetField("_isLockReadOnly",FLAGS)!.GetValue(formClaimEdit)!);
				Assert.IsTrue(Find(formClaimEdit,"butSave")!.Enabled);
				Assert.IsNull(Find(formClaimEdit,"panelLockBand"),"No band.");
				RecordLock? recordLock=RecordLocks.GetHolder(RecordLocks.TYPE_CLAIM,claimSample.Claim.ClaimNum,5);
				Assert.AreEqual(userodMe.UserNum,recordLock!.UserNum);
				Assert.AreEqual(ODEnvironment.MachineName,recordLock.ComputerName);
			}
			finally {
				CloseQuietly(formClaimEdit);
			}
			Assert.IsNull(RecordLocks.GetHolder(RecordLocks.TYPE_CLAIM,claimSample.Claim.ClaimNum,5),"Closing gives it back.");
		}

		[TestMethod]
		public void Gallery_ReadOnlyBand_And_EditNow() {
			string? folder=Environment.GetEnvironmentVariable(VARIABLE_GALLERY);
			if(string.IsNullOrEmpty(folder)) {
				Assert.Inconclusive("Opt-in: "+VARIABLE_GALLERY+" names the folder for the pictures.");
			}
			Directory.CreateDirectory(folder!);
			//At 100% with a claim's data; the 100% and 150% pair without data is drawn by FitGallery (UiRefreshTests, ClaimLockGallery).
			foreach(string suffix in new[] { "100" }) {
				ClaimSample claimSample=NewClaim();
				Userod userodOther=TakeByOther(claimSample.Claim.ClaimNum);
				Fb2Db.LogInWith(_arrayPerms);
				FormClaimEdit formClaimEdit=Open(claimSample);
				try {
					Save(formClaimEdit,Path.Combine(folder!,"fb2d-claim-read-only-"+suffix+".png"));
					RecordLocks.Release(RecordLocks.TYPE_CLAIM,claimSample.Claim.ClaimNum,userodOther.UserNum,COMPUTER_OTHER);
					typeof(FormClaimEdit).GetMethod("Lock_TimerTick",FLAGS)!.Invoke(formClaimEdit,new object?[] { null,EventArgs.Empty });
					Settle();
					Save(formClaimEdit,Path.Combine(folder!,"fb2d-claim-edit-now-"+suffix+".png"));
				}
				finally {
					CloseQuietly(formClaimEdit);
				}
			}
		}

		///<summary>The window's client area, as the galleries draw a window.</summary>
		private static void Save(FormClaimEdit formClaimEdit,string path) {
			Control control=formClaimEdit.PanelClient??(Control)formClaimEdit;
			using Bitmap bitmap=new Bitmap(control.Width,control.Height);
			control.DrawToBitmap(bitmap,new Rectangle(Point.Empty,control.Size));
			bitmap.Save(path,ImageFormat.Png);
		}
	}
}
