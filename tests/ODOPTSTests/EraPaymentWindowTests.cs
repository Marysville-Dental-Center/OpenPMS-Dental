// The ERA payment window (docs/port-notes/B-ERA.md, "Lines of the ERA without a row"): a line of the ERA for a procedure that is received already, or that is on a claim that was split off, is in the
// row of no procedure, and the window says so. Opened as the ERA window opens it. The pictures the owner reviews are opt-in: OPMS_ERA_LINES_GALLERY names their folder; the before pictures are made
// by the test Gallery with the code before the change. Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Windows.Forms;
using BERATests;
using CodeBase;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDental;
using OpenPmsDental.UI;
using OpenPmsDentalBusiness;
using UnitTestsCore;
using Claim=OpenPmsDentalBusiness.Claim;

namespace ODOPTSTests {
	[TestClass]
	public class EraPaymentWindowTests {
		public const string VARIABLE_FOLDER="OPMS_ERA_LINES_GALLERY";
		private const string TOTALS_DIFFER="Some of the EOB totals do not match the totals entered.  Continue?";
		private const string EMPTY="A total stays empty until the amount that can't be read is entered in its column.";
		private const int COL_INSPAY=9;
		private Patient _patient=new Patient();
		private Claim _claim=new Claim();
		private List<Procedure> _listProcedures=new List<Procedure>();
		private X835? _x835;

		[TestInitialize]
		public void TestInitialize() {
			ScratchDb.Begin();
			Security.CurUser=AccessRig.NewUser("Synthetic-ERA",null,AccessRig.NewGroup(EnumPermType.InsPayCreate,EnumPermType.InsPayEdit,EnumPermType.InsWriteOffEdit));
		}

		///<summary>A claim of two examinations with the same fee, sent. An ERA pays 48.00 for the first one and 40.00 for the second. first: "waits", "received" (48.00 was typed in Edit Claim),
		///"split off", or "unclear": split off, and the ERA's lines have no numbers. With "not read" the first line's amount cannot be read, with "nor the claim's" the claim's 88.00 neither.</summary>
		private void Create(string first) {
			string unique=Guid.NewGuid().ToString("N").Substring(0,8);
			_patient=PatientT.CreatePatient(suffix:unique,lName:"Sample",fName:"Jane");
			InsuranceInfo insuranceInfo=InsuranceT.AddInsurance(_patient,"Example Mutual "+unique);
			_listProcedures=Enumerable.Range(0,2).Select(x => ProcedureT.CreateProcedure(_patient,"D0120",ProcStat.C,"",60,new DateTime(2026,9,1))).ToList();
			_claim=ClaimT.CreateClaim(_listProcedures,insuranceInfo,"P","ERAW"+unique);
			DataCore.NonQ("UPDATE claimproc SET FeeBilled=60 WHERE ClaimNum="+POut.Long(_claim.ClaimNum));
			DataCore.NonQ("UPDATE claim SET ClaimFee=120,ClaimStatus='S' WHERE ClaimNum="+POut.Long(_claim.ClaimNum));
			if(first=="received") {
				DataCore.NonQ("UPDATE claimproc SET Status="+POut.Int((int)ClaimProcStatus.Received)+",InsPayAmt=48,WriteOff=12 WHERE ProcNum="+POut.Long(_listProcedures[0].ProcNum));
			}
			long GetNumber(int i) => first=="unclear" ? 0 : _listProcedures[i].ProcNum;
			string text=Era835Builder.Build(_claim.ClaimIdentifier,_patient.LName,_patient.FName,new DateTime(2026,9,1),new List<Era835Line> {
				new Era835Line("D0120",60,48,GetNumber(0),("CO","45",12m)),
				new Era835Line("D0120",60,40,GetNumber(1),("CO","45",20m)),
			});
			if(first.Contains("not read")) {
				text=text.Replace("SVC*AD:D0120*60*48*","SVC*AD:D0120*60*48.0O*");
			}
			if(first.Contains("nor the claim's")) {
				text=text.Replace("*1*120*88*","*1*120*88.0O*");
			}
			Etrans etrans=EtransT.Insert835Etrans(text,DateTime.Today);
			_x835=EtransT.Construct835(etrans,text,new List<ODTuple<Patient,long>> { new ODTuple<Patient,long>(_patient,_claim.ClaimNum) },out List<Etrans835Attach> _);
			_claim=Claims.GetClaim(_claim.ClaimNum);
			if(first=="split off" || first=="unclear") {
				Claim claimSplit=Claims.InsertSplitClaim(_claim,ClaimProcs.RefreshForClaim(_claim.ClaimNum).FindAll(x => x.ProcNum==_listProcedures[0].ProcNum));
				Claims.InsertEraSplitAttach(claimSplit.ClaimNum,etrans.EtransNum,_x835.ListClaimsPaid[0].ClpSegmentIndex);
				_claim=Claims.GetClaim(_claim.ClaimNum);
			}
		}

		private List<string> InWindow(Action<Form> action) {
			return AccessRig.Run(() => EtransL.ImportEraClaimData(_x835!,_x835!.ListClaimsPaid[0],_claim,_patient,ClaimProcs.RefreshForClaim(_claim.ClaimNum)),null,action);
		}

		private static string GetRows(GridOD gridOD) {
			return string.Join("; ",gridOD.ListGridRows.Select(x => (((ClaimProc)x.Tag).ProcNum==0 ? "total " : "")+x.Cells[COL_INSPAY].Text));
		}

		///<summary>With the like procedure waiting alone on the claim, the first line's 48.00 was in its row, and the 40.00 was a total payment. A line without a row is in the total payment neither.
		///</summary>
		[TestMethod]
		[DataRow("received","48.00; 40.00","its procedure is received already")]
		[DataRow("split off","40.00","its procedure is on a claim that was split off")]
		public void ALineWithoutARow_IsSaidWithItsReason_AndTheAmountsFollowWhatIsTyped(string first,string rows,string reason) {
			Create(first);
			InWindow(form => {
				Label label=AccessRig.Get<Label>(form,"_labelLinesWithoutRow");
				Assert.AreEqual("Not in a procedure's row: D0120, fee 60.00, paid 48.00. Reason: "+reason+".\r\nThe ERA paid 88.00 on the claim. Entered below from this ERA: 40.00. "
					+"48.00 of this ERA is not entered yet: check where it belongs.",label.Text);
				GridOD gridPayments=AccessRig.Get<GridOD>(form,"gridPayments");
				Assert.AreEqual(rows,GetRows(gridPayments));
				Assert.IsTrue(label.Visible && label.Bottom<=gridPayments.Top && label.Top>=AccessRig.Get<Control>(form,"butSplitProcs").Bottom,label.Bounds+" "+gridPayments.Bounds);
				Size size=TextRenderer.MeasureText(label.Text,label.Font);
				Assert.IsTrue(size.Width<=label.Width && size.Height<=label.Height,"The text fits: "+size+" "+label.Size);
				List<Color> listColors=AccessRig.Get<GridOD>(form,"gridProcedureBreakdown").ListGridRows.Select(x => x.ColorBackG).ToList();
				Assert.AreEqual(UiTheme.WarningSubtle,listColors[0]);
				Assert.AreNotEqual(UiTheme.WarningSubtle,listColors[1]);
				gridPayments.ListGridRows.Last().Cells[COL_INSPAY].Text="90.00";
				AccessRig.Call(form,"FillTotals");
				StringAssert.EndsWith(label.Text,"Entered below from this ERA: 90.00. The rows have 2.00 more than the ERA paid.");
			});
		}

		private static string GetTotals(Form form) {
			return string.Join("|",new[] { "textDedApplied","textInsPayAllowed","textInsPayAmt","textWriteOff" }.Select(x => AccessRig.Get<Control>(form,x).Text));
		}

		///<summary>The sum of the other rows looked like the whole. Where the claim's payment can be read, the Total Payment row has what the line lacks, and the sum is the ERA's.</summary>
		[TestMethod]
		[DataRow("not read","0.00||88.00|32.00")]
		[DataRow("not read, nor the claim's","0.00|||32.00")]
		public void ATotal_IsEmpty_UntilTheAmountThatCannotBeReadIsEntered(string first,string totals) {
			Create(first);
			InWindow(form => {
				Assert.AreEqual(totals,GetTotals(form));
				Label label=AccessRig.Get<Label>(form,"_labelLinesWithoutRow");
				StringAssert.EndsWith(label.Text,EMPTY);
				Size size=TextRenderer.MeasureText(label.Text,label.Font);
				Assert.IsTrue(size.Width<=label.Width && size.Height<=label.Height,"The text fits: "+size+" "+label.Size);
				GridOD gridPayments=AccessRig.Get<GridOD>(form,"gridPayments");
				if(first.Contains("nor")) {
					GridRow gridRow=gridPayments.ListGridRows.Single(x => x.Cells[COL_INSPAY].Text=="");
					gridRow.Cells[COL_INSPAY].Text="0";
					gridRow.Cells[COL_INSPAY-1].Text="48";
					AccessRig.Call(form,"FillTotals");
					Assert.AreEqual("0.00|88.00|40.00|32.00",GetTotals(form),"A 0 that was entered counts.");
					Assert.IsFalse(label.Text.Contains(EMPTY),label.Text);
				}
			});
		}

		///<summary>The cell of the line is blank. Save always asks about the totals, also when they look alike.</summary>
		[TestMethod]
		[DataRow("not read","total 48.00; ; 40.00","An amount for D0120 can't be read: \"48.0O\". Check the claim by hand.\r\n"
			+"The ERA paid 88.00 on the claim. Entered below from this ERA: 88.00, of it 48.00 in the Total Payment row.\r\n"+EMPTY)]
		[DataRow("not read, nor the claim's","; 40.00","An amount of this claim can't be read: \"88.0O\". Check the claim by hand.\r\n"
			+"An amount for D0120 can't be read: \"48.0O\". Check the claim by hand.\r\nEntered below from this ERA: 40.00.\r\n"+EMPTY)]
		public void AnAmountThatCannotBeRead_IsNamed_AndSaveAsks(string first,string rows,string said) {
			Create(first);
			List<string> listMessages=InWindow(form => {
				Assert.AreEqual(said,AccessRig.Get<Label>(form,"_labelLinesWithoutRow").Text);
				Assert.AreEqual(rows,GetRows(AccessRig.Get<GridOD>(form,"gridPayments")));
				//Empty and never 0.00, also the allowed amount, which is worked out from the paid one. The notice has the ERA's own text.
				Assert.AreEqual("60.00, 0.00, , ",string.Join(", ",AccessRig.Get<GridOD>(form,"gridProcedureBreakdown").ListGridRows[0].Cells.Skip(4).Take(4).Select(x => x.Text)));
				Assert.AreEqual(UiTheme.WarningSubtle,AccessRig.Get<GridOD>(form,"gridProcedureBreakdown").ListGridRows[0].ColorBackG);
				Assert.AreEqual(first.Contains("nor") ? " " : "88.00 88.00",AccessRig.Get<Control>(form,"textEobInsPayAllowed").Text+" "+AccessRig.Get<Control>(form,"textEobInsPayAmt").Text);
				AccessRig.Call(form,"butSave_Click");
			});
			Assert.AreEqual(1,listMessages.Count(x => x==TOTALS_DIFFER),string.Join(" | ",listMessages));
		}

		///<summary>Save asks once about the totals, and stores what is in the rows.</summary>
		[TestMethod]
		public void Save_AsksOnce_AndStoresTheOtherLineOnly() {
			Create("split off");
			List<string> listMessages=InWindow(form => AccessRig.Call(form,"butSave_Click"));
			Assert.AreEqual(1,listMessages.Count(x => x==TOTALS_DIFFER),string.Join(" | ",listMessages));
			ClaimProc claimProc=ClaimProcs.RefreshForClaim(_claim.ClaimNum).Single();
			Assert.AreEqual(_listProcedures[1].ProcNum,claimProc.ProcNum);
			Assert.AreEqual(40,claimProc.InsPayAmt,0.001);
			Assert.AreEqual(40,Claims.GetClaim(_claim.ClaimNum).InsPayAmt,0.001);
			ClaimProc claimProcSplit=ClaimProcs.RefreshForProc(_listProcedures[0].ProcNum).Single();
			Assert.AreEqual("NotReceived, 0",claimProcSplit.Status+", "+claimProcSplit.InsPayAmt);
		}

		[TestMethod]
		public void NothingIsSaid_WhenEveryLineHasItsRow() {
			Create("waits");
			InWindow(form => {
				Assert.IsFalse(form.Controls.Find("labelLinesWithoutRow",true).Any());
				GridOD gridPayments=AccessRig.Get<GridOD>(form,"gridPayments");
				Assert.AreEqual("48.00; 40.00",GetRows(gridPayments));
				Assert.IsTrue(gridPayments.Top-AccessRig.Get<Control>(form,"butSplitProcs").Bottom<20,"The rows have not moved.");
			});
		}

		[TestMethod]
		public void Gallery() {
			string folder=Environment.GetEnvironmentVariable(VARIABLE_FOLDER)??"";
			if(folder=="") {
				Assert.Inconclusive("Opt-in: "+VARIABLE_FOLDER+" names the folder for the pictures.");
			}
			Directory.CreateDirectory(folder);
			int zoomOld=ComputerPrefs.LocalComputer.Zoom;
			try {
				foreach(int percent in new[] { 100,150 }) {
					ComputerPrefs.LocalComputer.Zoom=percent;
					foreach((string first,string name) in new[] { ("received","1-procedure-received-already"),("split off","2-procedure-on-a-claim-split-off"),("unclear","3-unclear-which-of-two"),
						("waits","4-every-line-has-its-row"),("not read","5-an-amount-not-read"),("not read, nor the claim's","6-nor-the-claims") })
					{
						Create(first);
						InWindow(form => {
							Application.DoEvents();
							Panel panelClient=((FormODBase)form).PanelClient;
							using Bitmap bitmap=new Bitmap(panelClient.Width,panelClient.Height);
							panelClient.DrawToBitmap(bitmap,new Rectangle(Point.Empty,panelClient.Size));
							bitmap.Save(Path.Combine(folder,name+"-"+percent+".png"),ImageFormat.Png);
						});
					}
				}
			}
			finally {
				ComputerPrefs.LocalComputer.Zoom=zoomOld;
			}
		}
	}
}
