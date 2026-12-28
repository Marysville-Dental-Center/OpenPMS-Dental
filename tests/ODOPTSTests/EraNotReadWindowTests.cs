// What cannot be read in an ERA (docs/port-notes/READS-DEPOSITS.md, part 4) stands in a strip of the ERA window and of the window of one claim; a report that holds payments
// that were not listed says so. The pictures the owner reviews are opt-in: OPMS_ERA_NOT_READ_GALLERY names their folder. In the "before" ones the strip is taken off and the control below it has
// its old place, which is what the window was before. Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Threading;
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
	public class EraNotReadWindowTests {
		public const string VARIABLE_FOLDER="OPMS_ERA_NOT_READ_GALLERY";
		private const string LINE="An amount for D0120 can't be read: \"4O.00\". Check the claim by hand.";
		private const string DATE="A date for D1110 can't be read: \"20261340\". Check the claim by hand.";
		private const string PAYMENT="The amount of this payment can't be read: \"13O\". Check the ERA by hand; nothing of it is processed automatically.";
		private Patient _patient=new Patient();
		private Claim _claim=new Claim();
		private string _text="";
		private Etrans _etrans=new Etrans();
		private X835? _x835;

		[TestInitialize]
		public void TestInitialize() {
			ScratchDb.Begin();
			Security.CurUser=AccessRig.NewUser("Synthetic-ERA",null,AccessRig.NewGroup(EnumPermType.InsPayCreate,EnumPermType.InsPayEdit,EnumPermType.InsWriteOffEdit,EnumPermType.ClaimView));
		}

		///<summary>An ERA for a sent claim of two procedures: a letter O in the first one's payment, no date at the second one, and with isPaymentToo another one in the amount of the payment.</summary>
		private void Create(bool isPaymentToo,bool isReadable=false) {
			string unique=Guid.NewGuid().ToString("N").Substring(0,8);
			_patient=PatientT.CreatePatient(suffix:unique,lName:"Sample",fName:"Jane");
			InsuranceInfo insuranceInfo=InsuranceT.AddInsurance(_patient,"Example Mutual "+unique);
			List<Procedure> listProcedures=new[] { ("D0120",60),("D1110",110) }.Select(x => ProcedureT.CreateProcedure(_patient,x.Item1,ProcStat.C,"",x.Item2,new DateTime(2026,9,1))).ToList();
			_claim=ClaimT.CreateClaim(listProcedures,insuranceInfo,"P","ERAN"+unique);
			DataCore.NonQ("UPDATE claim SET ClaimFee=170,ClaimStatus='S' WHERE ClaimNum="+POut.Long(_claim.ClaimNum));
			_text=Era835Builder.Build(_claim.ClaimIdentifier,_patient.LName,_patient.FName,new DateTime(2026,9,1),new List<Era835Line> {
				new Era835Line("D0120",60,40,listProcedures[0].ProcNum,("CO","45",20m)),
				new Era835Line("D1110",110,90,listProcedures[1].ProcNum,("CO","45",20m)),
			});
			if(!isReadable) {
				_text=_text.Replace("SVC*AD:D0120*60*40**1","SVC*AD:D0120*60*4O.00**1");
				int idx=_text.LastIndexOf("DTM*472*20260901",StringComparison.Ordinal);
				_text=_text.Substring(0,idx)+"DTM*472*20261340"+_text.Substring(idx+16);
			}
			if(isPaymentToo) {
				_text=_text.Replace("BPR*I*130*","BPR*I*13O*");
			}
			_etrans=EtransT.Insert835Etrans(_text,DateTime.Today);
			_x835=EtransT.Construct835(_etrans,_text,new List<ODTuple<Patient,long>> { new ODTuple<Patient,long>(_patient,_claim.ClaimNum) },out List<Etrans835Attach> _);
			_claim=Claims.GetClaim(_claim.ClaimNum);
		}

		private void InEra(Action<Form> action) {
			AccessRig.Run(() => {
				using FormEtrans835Edit formEtrans835Edit=new FormEtrans835Edit { EtransCur=_etrans,MessageText835=_text,TranSetId835=_etrans.TranSetId835 };
				formEtrans835Edit.ShowDialog();
			},null,action);
		}

		private void InClaim(Action<Form> action) {
			AccessRig.Run(() => {
				using FormEtrans835ClaimEdit formEtrans835ClaimEdit=new FormEtrans835ClaimEdit(_x835!,_x835!.ListClaimsPaid[0]);
				formEtrans835ClaimEdit.ShowDialog();
			},null,action);
		}

		private void InReport(Action<Form> action) {
			_etrans.Etype=EtransType.TextReport;
			Etranss.Update(_etrans);
			AccessRig.Run(() => {
				using FormEtransEdit formEtransEdit=new FormEtransEdit { EtransCur=_etrans };
				formEtransEdit.ShowDialog();
			},null,form => {
				Assert.IsTrue(SpinWait.SpinUntil(() => {//it is read in the background
					Application.DoEvents();
					return form.Controls.Find("labelErasNotListed",true).Length>0;
				},TimeSpan.FromSeconds(20)),"The strip never came.");
				action(form);
			});
		}

		private static void AssertStrip(Form form,string name,string below,string text) {
			Label label=(Label)form.Controls.Find(name,true).Single();
			Control controlBelow=AccessRig.Get<Control>(form,below);
			Assert.AreEqual(text,label.Text);
			Assert.AreEqual(UiTheme.WarningSubtle,label.BackColor);
			Assert.IsTrue(label.Visible && label.Bottom<=controlBelow.Top && label.Left==controlBelow.Left && label.Width==controlBelow.Width,label.Bounds+" "+controlBelow.Bounds);
			Assert.IsFalse(label.Parent!.Controls.Cast<Control>().Any(x => x!=label && x.Visible && x.Bounds.IntersectsWith(label.Bounds)),"Something is under the strip.");
			Size size=TextRenderer.MeasureText(label.Text,label.Font,new Size(label.Width-label.Padding.Horizontal,int.MaxValue),TextFormatFlags.WordBreak);
			Assert.IsTrue(size.Height<=label.Height,"The text fits: "+size+" "+label.Size);
		}

		[TestMethod]
		public void TheEraWindow_SaysWhatCannotBeRead() {
			Create(isPaymentToo:true);
			InEra(form => AssertStrip(form,"labelNotRead","gridClaimDetails",PAYMENT+"\r\n"+string.Join("\r\n",_x835!.ListClaimsPaid[0].ListNotRead.Select(x => _x835.ListClaimsPaid[0].PatientName.ToString(false)+": "+x.GetWords()))));
		}

		[TestMethod]
		public void TheClaimWindow_SaysWhatCannotBeRead() {
			Create(isPaymentToo:false);
			InClaim(form => AssertStrip(form,"labelNotRead","gridProcedureBreakdown",LINE+"\r\n"+DATE));
		}

		[TestMethod]
		public void AReportWithPayments_SaysThatTheyWereNotListed() {
			Create(isPaymentToo:false,isReadable:true);
			InReport(form => AssertStrip(form,"labelErasNotListed","textMessageText","This file holds insurance payments (ERAs) that were not listed."));
		}

		[TestMethod]
		public void NothingIsSaid_WhenAllCanBeRead() {
			Create(isPaymentToo:false,isReadable:true);
			InEra(form => Assert.AreEqual(0,form.Controls.Find("labelNotRead",true).Length));
			InClaim(form => Assert.AreEqual(0,form.Controls.Find("labelNotRead",true).Length));
		}

		[TestMethod]
		public void TheStrip_StaysAsWideAsTheList_WhenTheWindowGrows() {
			Create(isPaymentToo:true);
			InEra(form => {
				string text=form.Controls.Find("labelNotRead",true).Single().Text;
				form.Size=new Size(form.Width+200,form.Height+100);
				Application.DoEvents();
				AssertStrip(form,"labelNotRead","gridClaimDetails",text);
			});
		}

		///<summary>With the zoom, the last columns were outside the list: the amounts of the provider adjustments could not be seen.</summary>
		[DataTestMethod]
		[DataRow(100)]
		[DataRow(150)]
		public void EveryColumn_IsInView(int percent) {
			int zoomOld=ComputerPrefs.LocalComputer.Zoom;
			try {
				ComputerPrefs.LocalComputer.Zoom=percent;
				Create(isPaymentToo:false,isReadable:true);
				InEra(form => AssertColumns(form,"gridProviderAdjustments"));
				InClaim(form => AssertColumns(form,"gridClaimAdjustments","gridProcedureBreakdown","gridAdjudicationInfo","gridSupplementalInfo"));
				AccessRig.Run(() => {
					using FormEtrans835ProcEdit formEtrans835ProcEdit=new FormEtrans835ProcEdit(_x835!.ListClaimsPaid[0].ListProcs[0]);
					formEtrans835ProcEdit.ShowDialog();
				},null,form => AssertColumns(form,"gridProcedureAdjustments","gridRemarks","gridSupplementalInfo"));
			}
			finally {
				ComputerPrefs.LocalComputer.Zoom=zoomOld;
			}
		}

		private static void AssertColumns(Form form,params string[] arrayNames) {
			foreach(string name in arrayNames) {
				GridOD gridOD=AccessRig.Get<GridOD>(form,name);
				GridColumn gridColumnLast=gridOD.Columns[gridOD.Columns.Count-1];
				Assert.IsTrue(gridColumnLast.State.Right<=gridOD.Width && Enumerable.Range(0,gridOD.Columns.Count).All(x => gridOD.Columns[x].State.Width>0),form.Name+"."+name+": "+gridColumnLast.State.Right+" of "+gridOD.Width);
			}
		}

		[TestMethod]
		public void Gallery() {
			string folder=Environment.GetEnvironmentVariable(VARIABLE_FOLDER)??"";
			if(folder=="") {
				Assert.Inconclusive("Opt-in: "+VARIABLE_FOLDER+" names the folder for the pictures.");
			}
			int zoomOld=ComputerPrefs.LocalComputer.Zoom;
			try {
				foreach(int percent in new[] { 100,150 }) {
					ComputerPrefs.LocalComputer.Zoom=percent;
					void Draw(Form form,string name,string below,string file) {
						Application.DoEvents();
						Save(form,Path.Combine(folder,"after"),file+"-"+percent+".png");
						Control label=form.Controls.Find(name,true).Single();
						Control controlBelow=AccessRig.Get<Control>(form,below);
						Rectangle rectangle=Rectangle.Union(label.Bounds,controlBelow.Bounds);
						label.Visible=false;
						controlBelow.Bounds=rectangle;
						form.Refresh();
						Application.DoEvents();
						Save(form,Path.Combine(folder,"before"),file+"-"+percent+".png");
					}
					Create(isPaymentToo:true);
					InEra(form => Draw(form,"labelNotRead","gridClaimDetails","1-era"));
					Create(isPaymentToo:false);
					InClaim(form => Draw(form,"labelNotRead","gridProcedureBreakdown","2-claim-of-the-era"));
					Create(isPaymentToo:false,isReadable:true);
					InReport(form => Draw(form,"labelErasNotListed","textMessageText","3-report"));
				}
			}
			finally {
				ComputerPrefs.LocalComputer.Zoom=zoomOld;
			}
			Assert.AreEqual(12,Directory.GetFiles(folder,"*.png",SearchOption.AllDirectories).Length);
		}

		private static void Save(Form form,string folder,string file) {
			Directory.CreateDirectory(folder);
			Panel panelClient=((FormODBase)form).PanelClient;
			using Bitmap bitmap=new Bitmap(panelClient.Width,panelClient.Height);
			panelClient.DrawToBitmap(bitmap,new Rectangle(Point.Empty,panelClient.Size));
			bitmap.Save(Path.Combine(folder,file),ImageFormat.Png);
		}
	}
}
