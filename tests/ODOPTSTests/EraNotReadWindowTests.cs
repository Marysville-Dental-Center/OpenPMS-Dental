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
using OpenPmsDentalBusiness.SheetFramework;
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

		///<summary>Empty, and never 0.00 or a date from elsewhere: the ERA window, the claim's, the line's, the one that picks a claim, and on paper.</summary>
		[TestMethod]
		public void WhatCannotBeRead_IsEmptyInEveryWindow_AndSoIsATotalWithIt() {
			Create(isPaymentToo:true);
			InEra(form => {
				Assert.AreEqual("",AccessRig.Get<Control>(form,"textPaymentAmount").Text);
				Assert.AreEqual("130.00 0.00 130.00",GetTexts(form,"textClaimInsPaidSum","textProjAdjAmtSum","textPayAmountCalc"));//the claim's own payment can be read
			});
			_text=_text.Replace("*170*130*","*17O*13O*");
			_x835=new X835(_etrans,_text,_etrans.TranSetId835,Etrans835Attaches.GetForEtrans(_etrans.EtransNum));
			InEra(form => {
				GridOD gridOD=AccessRig.Get<GridOD>(form,"gridClaimDetails");
				string GetCell(string heading) => gridOD.ListGridRows[0].Cells[Enumerable.Range(0,gridOD.Columns.Count).Single(x => gridOD.Columns[x].Heading==heading)].Text;
				Assert.AreEqual("||40.00",GetCell("ClaimFee")+"|"+GetCell("InsPaid")+"|"+GetCell("Writeoff"));
				Assert.AreEqual(" 0.00 ",GetTexts(form,"textClaimInsPaidSum","textProjAdjAmtSum","textPayAmountCalc"));
			});
			InClaim(form => {
				Assert.AreEqual("  ",GetTexts(form,"textClaimFee","textClaimFee2","textInsPaid"));
				Assert.AreEqual("0.00 40.00 ",GetTexts(form,"textClaimAdjAmtSum","textProcAdjAmtSum","textInsPaidCalc"));
				GridOD gridOD=AccessRig.Get<GridOD>(form,"gridProcedureBreakdown");
				Assert.AreEqual("60.00||0.00|0.00|20.00",string.Join("|",gridOD.ListGridRows[0].Cells.Skip(3).Select(x => x.Text)));
				Assert.AreEqual("110.00|90.00|0.00|0.00|20.00",string.Join("|",gridOD.ListGridRows[1].Cells.Skip(3).Select(x => x.Text)));
			});
			string sums="";
			string InLine(int index) {
				string texts="";
				AccessRig.Run(() => {
					using FormEtrans835ProcEdit formEtrans835ProcEdit=new FormEtrans835ProcEdit(_x835!.ListClaimsPaid[0].ListProcs[index]);
					formEtrans835ProcEdit.ShowDialog();
				},null,form => {
					texts=AccessRig.Get<Control>(form,"textProcFee").Text+"|"+AccessRig.Get<Control>(form,"textInsPaid").Text+"|"+AccessRig.Get<Control>(form,"textDateService").Text;
					sums=GetTexts(form,"textPatRespSum","textContractualObligSum","textPayorReductionSum","textOtherAdjustmentSum","textInsPaidCalc");
				});
				return texts;
			}
			Assert.AreEqual("60.00||"+new DateTime(2026,9,1).ToShortDateString(),InLine(0));
			Assert.AreEqual("0.00 20.00 0.00 0.00 40.00",sums);
			Assert.AreEqual("110.00|90.00|",InLine(1));
			Assert.AreEqual("0.00 20.00 0.00 0.00 90.00",sums);
			_text=_text.Replace("CAS*CO*45*20","CAS*CO*45*2O");
			_x835=new X835(_etrans,_text,_etrans.TranSetId835,Etrans835Attaches.GetForEtrans(_etrans.EtransNum));
			InLine(1);
			Assert.AreEqual("0.00  0.00 0.00 ",sums);
			_text=_text.Replace("CAS*CO*45*2O","CAS*CO*45*20");
			_x835=new X835(_etrans,_text,_etrans.TranSetId835,Etrans835Attaches.GetForEtrans(_etrans.EtransNum));
			AccessRig.Run(() => {
				using FormEtrans835ClaimSelect formEtrans835ClaimSelect=new FormEtrans835ClaimSelect(_patient.PatNum,_x835!.ListClaimsPaid[0]);
				formEtrans835ClaimSelect.ShowDialog();
			},null,form => Assert.AreEqual("",AccessRig.Get<Control>(form,"textClaimFee").Text));
			Sheet sheet=SheetUtil.CreateSheet(SheetsInternal.GetSheetDef(SheetInternalType.ERA));
			SheetParameter.GetParamByName(sheet.Parameters,"ERA").ParamValue=_x835;
			SheetFiller.FillFields(sheet);
			Assert.AreEqual("",sheet.SheetFields.First(x => x.FieldName=="InsPaid").FieldValue);
			System.Data.DataTable table=SheetDataTableUtil.GetDataTableForGridType(sheet,null,"EraClaimsPaid",null,null);
			Assert.AreEqual("60.00|0.00|20.00|0.00|0.00| 110.00|0.00|20.00|0.00|0.00|90.00",string.Join(" ",table.Rows.Cast<System.Data.DataRow>().Select(x => string.Join("|",
				new[] { "FeeBilled","PatResp","Contractual","PayorReduct","OtherAdjust","InsPaid" }.Select(y => x[y])))));
			sheet=SheetUtil.CreateSheet(SheetsInternal.GetSheetDef(SheetInternalType.ERAGridHeader));
			SheetParameter.GetParamByName(sheet.Parameters,"EraClaimPaid").ParamValue=_x835!.ListClaimsPaid[0];
			SheetParameter.GetParamByName(sheet.Parameters,"ClaimIndexNum").ParamValue=1;
			SheetFiller.FillFields(sheet);
			Assert.AreEqual("",string.Concat(sheet.SheetFields.Where(x => x.FieldName=="ClaimFee" || x.FieldName=="InsPaid").Select(x => x.FieldValue)));
		}

		///<summary>The list of ERAs, from the database: listed whatever amount is asked for, and without an amount, not with 0.00.</summary>
		[TestMethod]
		public void TheList_HasAnEraWhoseAmountCannotBeRead_WhateverAmountIsAskedFor() {
			foreach(bool isPaymentNotRead in new[] { true,false }) {
				Create(isPaymentToo:isPaymentNotRead);
				Etrans835s.Upsert(new Etrans835 { EtransNum=_etrans.EtransNum },_x835!);
				foreach((string amountMin,string amountMax) in new[] { ("",""),("500",""),("500","900"),("","10") }) {
					EraData eraData=EtransL.GetEraDataFiltered(true,new List<X835Status>(),new List<long>(),amountMin,amountMax,DateTime.Today.AddDays(-1),DateTime.Today,"","","",false,true);
					string name=isPaymentNotRead+" "+amountMin+"-"+amountMax;
					Assert.AreEqual(isPaymentNotRead || amountMin+amountMax=="",eraData.ListEtrans.Any(x => x.EtransNum==_etrans.EtransNum),name);
					Assert.AreEqual(isPaymentNotRead,eraData.HashSetInsPaidNotRead.Contains(_etrans.EtransNum),name);
				}
			}
		}

		private static string GetTexts(Form form,params string[] arrayNames) {
			return string.Join(" ",arrayNames.Select(x => AccessRig.Get<Control>(form,x).Text));
		}

		[TestMethod]
		public void AReportWithPayments_SaysThatTheyWereNotListed() {
			Create(isPaymentToo:false,isReadable:true);
			InReport(form => AssertStrip(form,"labelErasNotListed","textMessageText","This file holds insurance payments (ERAs) that were not listed."));
		}

		///<summary>The payer's remarks are longer than the column: Save takes them, shortened, whether the program read the message or the OpenPMS API did. What somebody types is refused, and stays.</summary>
		[DataTestMethod]
		[DataRow(false)]
		[DataRow(true)]
		public void ThePayersLongRemark_IsTakenShortened_AndATypedOneIsRefused(bool isOfApi) {
			Create(isPaymentToo:false,isReadable:true);
			int idx=_text.LastIndexOf("CAS*CO*45*20~",StringComparison.Ordinal);
			_text=_text.Insert(idx,"CAS*CO*97*1~CAS*CO*253*1~CAS*OA*23*1~CAS*PR*1*1~CAS*PR*2*1~CAS*PI*45*1~");
			_x835=new X835(_etrans,_text,_etrans.TranSetId835,Etrans835Attaches.GetForEtrans(_etrans.EtransNum));
			Hx835_Claim hx835_Claim=_x835.ListClaimsPaid[0];
			string remarks=string.Join("\r\n",hx835_Claim.ListProcs[1].GetRemarks().Split(new[] { "\r\n" },StringSplitOptions.None).Distinct());
			Assert.IsTrue(remarks.Length>255,"The payer's: "+remarks.Length);
			List<ClaimProc> listClaimProcs=ClaimProcs.RefreshForClaim(_claim.ClaimNum);
			if(isOfApi) {
				listClaimProcs=listClaimProcs.ConvertAll(x => ClaimsPaymentRouted.MakeClaimProc(new OpenPmsDentalBusiness.Api.EraClaimPreviewRowsItem { ClaimProcNum=x.ClaimProcNum,ProcNum=x.ProcNum,Status="Received",
					InsPayAmt=40,Remarks=remarks },_claim,listClaimProcs,0));
			}
			else {
				Etranss.TryImportEraClaimData(_x835,hx835_Claim,_claim,_patient,isAutomatic:false,listClaimProcs,0);
			}
			Family family=Patients.GetFamily(_patient.PatNum);
			List<InsSub> listInsSubs=InsSubs.RefreshForFam(family);
			AccessRig.Run(() => {
				using FormEtrans835ClaimPay formEtrans835ClaimPay=new FormEtrans835ClaimPay(_x835,hx835_Claim,_claim,_patient,family,InsPlans.RefreshForSubList(listInsSubs),PatPlans.Refresh(_patient.PatNum),listInsSubs,
					isSupplementalPay:false) { ListClaimProcs=listClaimProcs };
				formEtrans835ClaimPay.ShowDialog();
			},null,form => {
				void Save() => form.GetType().GetMethod("SaveGridChanges",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic)!.Invoke(form,null);
				Save();
				string stored=listClaimProcs.Single(x => x.ProcNum==hx835_Claim.ListProcs[1].ProcNum).Remarks;
				Assert.IsTrue(stored.Length<=255 && stored.EndsWith("...") && remarks.StartsWith(stored.Substring(0,stored.Length-3)),stored);
				GridOD gridOD=AccessRig.Get<GridOD>(form,"gridPayments");
				gridOD.ListGridRows[0].Cells[AccessRig.Get<int>(form,"_idxRemarks")].Text=new string('x',298);
				Exception exception=Assert.ThrowsExactly<System.Reflection.TargetInvocationException>(Save).InnerException!;
				Assert.AreEqual("\"Remarks\" is too long to save: it can have 255 characters and has 298. Please shorten it.",exception.Message);
				Assert.AreEqual(298,gridOD.ListGridRows[0].Cells[AccessRig.Get<int>(form,"_idxRemarks")].Text.Length);
			});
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
				InEra(form => {
					AssertColumns(form,"gridProviderAdjustments","gridClaimDetails");
					AssertHeadings(AccessRig.Get<GridOD>(form,"gridClaimDetails"));
				});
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

		///<summary>No word of a heading is broken ("Rec d", "Identifi"), and there is no scrollbar at the bottom. The stored widths stay.</summary>
		private static void AssertHeadings(GridOD gridOD) {
			Assert.IsFalse(gridOD.HScrollVisible);
			using Graphics g=gridOD.CreateGraphics();
			using Font font=new Font(UiTheme.FontGridBold.FontFamily,UiTheme.FontGridBold.Size*gridOD.Columns[2].State.Width/gridOD.Columns[2].ColWidth,FontStyle.Bold);
			for(int i=0;i<gridOD.Columns.Count;i++) {
				foreach(string word in gridOD.Columns[i].Heading.Split(new[] { ' ','\r','\n' },StringSplitOptions.RemoveEmptyEntries)) {
					float width=g.MeasureString(word,font).Width;
					Assert.IsTrue(width<=gridOD.Columns[i].State.Width+0.5f,word+": "+width+" of "+gridOD.Columns[i].State.Width);
				}
			}
			Assert.AreEqual("32 70 80 50 56 70",string.Join(" ",DisplayFields.EraClaimPaid.ListDefaults.Take(6).Select(x => x.Width)));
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
