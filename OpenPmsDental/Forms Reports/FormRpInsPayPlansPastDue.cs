using System;
using System.Collections.Generic;
using System.Data;
using System.Drawing;
using System.Text;
using System.Windows.Forms;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api.ReportsArea;
using System.Linq;
using OpenPmsDental.UI;
using System.Drawing.Printing;
using System.IO;
using CodeBase;
using ApiException=OpenPmsDentalBusiness.Api.ApiException;
using ReportRunRequest=OpenPmsDentalBusiness.Api.ReportRunRequest;

namespace OpenPmsDental {
	public partial class FormRpInsPayPlansPastDue:FormODBase {
		private bool _headingPrinted;
		private int _pagesPrinted;
		private int _headingPrintH;
		private List<PayPlanExtended> _listPayPlanExtended;
		///<summary>RD-8: the plans with an overdue charge, however old, of every provider and clinic the user may see. Null: read from the database into _listPayPlanExtended.</summary>
		private List<PastDueRow> _listPastDueRows;
		private List<Provider> _listProviders;
		//private List<Clinic> _listClinics;

		public FormRpInsPayPlansPastDue() {
			InitializeComponent();
			InitializeLayoutManager();
			Lan.F(this);
		}

		private void FormRpInsPayPlansPastDue_Load(object sender,EventArgs e) {
			SetFilterControlsAndAction(() => FillGrid(),
				(int)TimeSpan.FromSeconds(0.3).TotalMilliseconds,
				textDaysPastDue);
			FillProvs();
			if(!LoadData()) {
				DialogResult=DialogResult.Cancel;
				return;
			}
			FillGrid();
		}

		private void FillProvs() {
			_listProviders=Providers.GetListReports();
			comboProvs.IncludeAll=true;
			comboProvs.Items.AddProvsFull(_listProviders);
			comboProvs.IsAllSelected=true;
		}

		///<summary>Retrieves data and uses them to create new PayPlanExtended objects.
		///Heavy lifting (db calls and double loops) done here once upon load.  This also gets called if the user clicks "Refresh Data".</summary>
		private bool LoadData() {
			if(ReportRuns.IsByApi("InsurancePayPlansPastDue")) {
				if(!TryReadPastDue()) {
					return false;
				}
				if(_listPastDueRows.Count==0) {
					MsgBox.Show(this,"There are no insurance payment plans past due.");
					return false;
				}
				return true;
			}
			List<PayPlan> listPayPlans;
			List<PayPlanCharge> listPayPlanCharges;
			List<ClaimProc> listPayPlanClaimProcs;
			List<Patient> listPatients;
			List<InsPlan> listInsPlans;
			listPayPlans=PayPlans.GetAllOpenInsPayPlans();
      if(listPayPlans.Count==0) {
        MsgBox.Show(this,"There are no insurance payment plans past due.");
        return false;
      }
			listPayPlanCharges=PayPlanCharges.GetForPayPlans(listPayPlans.Select(x => x.PayPlanNum).ToList()).Where(x => x.ChargeType == PayPlanChargeType.Debit).ToList();
			listPayPlanClaimProcs=ClaimProcs.GetForPayPlans(listPayPlans.Select(x => x.PayPlanNum).ToList()
				,new List<ClaimProcStatus>() {ClaimProcStatus.Received,ClaimProcStatus.Supplemental,ClaimProcStatus.CapClaim });
			listPatients=Patients.GetLimForPats(listPayPlans.Select(x => x.PatNum).ToList());
			listInsPlans=InsPlans.GetPlans(listPayPlans.Select(x => x.PlanNum).ToList());
			_listPayPlanExtended=new List<PayPlanExtended>();
			foreach(PayPlan plan in listPayPlans) {
				//for each payplan, create a PayPlanExtended object which contains all of the payment plan's information and it's charges.
				//pass in the plan, the list of associated charges, and the list of associated claimprocs (payments).
				_listPayPlanExtended.Add(new PayPlanExtended(plan,
					listPatients.FirstOrDefault(x => x.PatNum == plan.PatNum),
					listPayPlanCharges.Where(x => x.PayPlanNum == plan.PayPlanNum).ToList(),
					listPayPlanClaimProcs.Where(x => x.PayPlanNum == plan.PayPlanNum).ToList(),
					listInsPlans.FirstOrDefault(x => x.PlanNum == plan.PlanNum)));
			}
			//As from the API: open plans that are not past due, or of clinics that the user doesn't have, are none.
			List<long> listClinicNumsOfAll=Clinics.GetClinicNumsOfAll(Security.CurUser);//empty: no limit
			if(!_listPayPlanExtended.Exists(x => x.DaysOverdue>=1
				&& (!PrefC.HasClinicsEnabled || listClinicNumsOfAll.Count==0 || Clinics.IsInClinics(x.ListPayPlanCharges[0].ClinicNum,listClinicNumsOfAll))))
			{
				MsgBox.Show(this,"There are no insurance payment plans past due.");
				return false;
			}
      return true;
		}

		///<summary>RD-8: reads the plans through the OpenPMS API. The providers, the clinics and the days are left to FillGrid, as from the database. False when the user cancelled or was told why not.</summary>
		private bool TryReadPastDue() {
			ReportAnswer reportAnswer=ReportRunL.Run("InsurancePayPlansPastDue",new ReportRunRequest {
				Options=ReportRunL.ToOptions(("DaysPastDue",0))
			});
			if(reportAnswer==null) {
				return false;
			}
			try {
				_listPastDueRows=reportAnswer.GetTable("PayPlans").Rows.Select(x => new PastDueRow {
					Patient=x.GetText("Patient"),
					DateLastPayment=x.GetDate("DateLastPayment"),
					ChargesOverdue=x.GetNum("ChargesOverdue"),
					Amount=x.GetMoney("Amount"),
					DaysOverdue=x.GetNum("DaysOverdue"),
					Carrier=x.GetText("Carrier"),
					CarrierPhone=x.GetText("CarrierPhone"),
					ProvNum=x.GetNum("ProvNum"),
					ClinicNum=PrefC.HasClinicsEnabled ? x.GetNum("ClinicNum") : 0//only a practice with clinics gets the column
				}).ToList();
				return true;
			}
			catch(ApiException ex) {//an answer without a column
				ReportRunL.Tell("InsurancePayPlansPastDue",ex);
				return false;
			}
		}

		///<summary>Actually fill the grid with the data. Filtering based on the user-defined criteria gets done here.</summary>
		private void FillGrid() {
			//get the user-entered filter values.
			int daysPassedFilter=PIn.Int(textDaysPastDue.Text,false); //returns 0 if exceptions are thrown.
			List<long> listProvNums=comboProvs.GetSelectedProvNums();
			List<long> listClinicNumsOfAll=Clinics.GetClinicNumsOfAll(Security.CurUser);//empty: no limit
			//fill the grid
			gridMain.BeginUpdate();
			//columns
			gridMain.Columns.Clear();
			GridColumn col = new GridColumn(Lan.g("TableInsPayPlanPastDue","Patient"),180);
			gridMain.Columns.Add(col);
			col = new GridColumn(Lan.g("TableInsPayPlanPastDue","DateLastPmt"),90);
			gridMain.Columns.Add(col);
			col = new GridColumn(Lan.g("TableInsPayPlanPastDue","#Overdue"),75);
			gridMain.Columns.Add(col);
			col = new GridColumn(Lan.g("TableInsPayPlanPastDue","AmtOverdue"),90);
			gridMain.Columns.Add(col);
			col = new GridColumn(Lan.g("TableInsPayPlanPastDue","DaysOverdue"),90);
			gridMain.Columns.Add(col);
			col = new GridColumn(Lan.g("TableInsPayPlanPastDue","CarrierName/Phone"),180){ IsWidthDynamic=true,IsPhoneNumber=true };//CRM-3c (docs/specs/click-to-call.md, section 7.3): Call <number> in the cell's menu when the softphone is on (the parser takes the "Ph:" line)
			gridMain.Columns.Add(col);
			//rows
			gridMain.ListGridRows.Clear();
			if(_listPastDueRows!=null) {
				foreach(PastDueRow pastDueRow in _listPastDueRows.Where(x => x.DaysOverdue>=daysPassedFilter && x.DaysOverdue>=1)) {
					if(!comboProvs.IsAllSelected && !listProvNums.Contains(pastDueRow.ProvNum)) {
						continue;
					}
					if(PrefC.HasClinicsEnabled && !comboClinics.IsAllSelected && !comboClinics.ListClinicNumsSelected.Contains(pastDueRow.ClinicNum)) {
						continue;//with All, the answer has only the user's clinics
					}
					gridMain.ListGridRows.Add(MakeRow(pastDueRow));
				}
				gridMain.EndUpdate();
				return;
			}
			foreach(PayPlanExtended payPlanCur in _listPayPlanExtended) {
				if(daysPassedFilter > payPlanCur.DaysOverdue || payPlanCur.DaysOverdue < 1) {
					continue;
				}
				if(!comboProvs.IsAllSelected && !listProvNums.Contains(payPlanCur.ListPayPlanCharges[0].ProvNum)) {
					continue;
				}
				if(PrefC.HasClinicsEnabled 
					&& (!comboClinics.IsAllSelected || listClinicNumsOfAll.Count>0)
					&& !Clinics.IsInClinics(payPlanCur.ListPayPlanCharges[0].ClinicNum,comboClinics.IsAllSelected ? listClinicNumsOfAll : comboClinics.ListClinicNumsSelected))
				{
					continue;
				}
				gridMain.ListGridRows.Add(MakeRow(new PastDueRow {
					Patient=payPlanCur.PatientCur.LName + ", " + payPlanCur.PatientCur.FName,
					DateLastPayment=payPlanCur.DateLastPayment,
					ChargesOverdue=payPlanCur.NumChargesOverdue,
					Amount=(decimal)payPlanCur.AmtOverdue,
					DaysOverdue=payPlanCur.DaysOverdue,
					Carrier=payPlanCur.CarrierCur.CarrierName,
					CarrierPhone=payPlanCur.CarrierCur.Phone
				}));
			}
			gridMain.EndUpdate();
		}

		private static GridRow MakeRow(PastDueRow pastDueRow) {
			GridRow row=new GridRow();
			row.Cells.Add(pastDueRow.Patient);
			row.Cells.Add(pastDueRow.DateLastPayment.ToShortDateString());
			row.Cells.Add(pastDueRow.ChargesOverdue.ToString());
			row.Cells.Add(pastDueRow.Amount.ToString("f"));
			row.Cells.Add(pastDueRow.DaysOverdue.ToString());
			row.Cells.Add(pastDueRow.Carrier+"\r\n"+Lan.g("TableInsPayPlanPastDue","Ph:")+" "+pastDueRow.CarrierPhone);
			return row;
		}

		private void ComboProvs_SelectionChangeCommitted(object sender, EventArgs e){
			FillGrid();
		}

		private void ComboClinics_SelectionChangeCommitted(object sender, EventArgs e){
			FillGrid();
		}

		//Copied from FormRpOutstandingIns.cs
		private void butPrint_Click(object sender,EventArgs e) {
			_pagesPrinted=0;
			_headingPrinted=false;
			PrinterL.TryPrintOrDebugRpPreview(pd_PrintPage,PrintedItem.Of(PrintedKind.InsPayPlansPastDue));
		}

		//Copied from FormRpOutstandingIns.cs
		private void pd_PrintPage(object sender,System.Drawing.Printing.PrintPageEventArgs e) {
			Rectangle bounds=e.MarginBounds;
			//new Rectangle(50,40,800,1035);//Some printers can handle up to 1042
			Graphics g=e.Graphics;
			string text;
			Font headingFont=new Font("Arial",13,FontStyle.Bold);
			Font subHeadingFont=new Font("Arial",10,FontStyle.Bold);
			int yPos=bounds.Top;
			int center=bounds.X+bounds.Width/2;
			#region printHeading
			if(!_headingPrinted) {
				text=Lan.g(this,"Outstanding Insurance Payment Plans");
				g.DrawString(text,headingFont,Brushes.Black,center-g.MeasureString(text,headingFont).Width/2,yPos);
				yPos+=(int)g.MeasureString(text,headingFont).Height;
				if(comboProvs.IsAllSelected) {
					text="For All Providers";
				}
				else {
					text="For Providers: ";
					for(int i = 0;i<comboProvs.SelectedIndices.Count;i++) {
						if(i!=0) {
							text+=", ";
						}
						int selectedIdx=comboProvs.SelectedIndices[i];
						text+=comboProvs.Items.GetAbbrShowingAt(selectedIdx);
					}
				}
				g.DrawString(text,subHeadingFont,Brushes.Black,center-g.MeasureString(text,subHeadingFont).Width/2,yPos);
				yPos+=(int)g.MeasureString(text,headingFont).Height;
				text="For Clinics: "+comboClinics.GetStringSelectedClinics();
				g.DrawString(text,subHeadingFont,Brushes.Black,center-g.MeasureString(text,subHeadingFont).Width/2,yPos);
				yPos+=20;
				_headingPrinted=true;
				_headingPrintH=yPos;
			}
			#endregion
			yPos=gridMain.PrintPage(g,_pagesPrinted,bounds,_headingPrintH);
			_pagesPrinted++;
			if(yPos==-1) {
				e.HasMorePages=true;
			}
			else {
				e.HasMorePages=false;
				//text="Total: $"+total.ToString("F");
				//g.DrawString(text,subHeadingFont,Brushes.Black,center+gridMain.Width/2-g.MeasureString(text,subHeadingFont).Width-10,yPos);
			}
			g.Dispose();
		}

		//Copied from FormRpOutstandingIns.cs
		private void butExport_Click(object sender,System.EventArgs e) {
			string fileName=Lan.g(this,"Outstanding Insurance Payment Plans");
			string filePath=ODFileUtils.CombinePaths(Path.GetTempPath(),fileName);
			SaveFileDialog saveFileDialog=new SaveFileDialog();
			saveFileDialog.AddExtension=true;
			saveFileDialog.FileName=fileName;
			if(!Directory.Exists(PrefC.GetString(PrefName.ExportPath))) {
				try {
					Directory.CreateDirectory(PrefC.GetString(PrefName.ExportPath));
					saveFileDialog.InitialDirectory=PrefC.GetString(PrefName.ExportPath);
				}
				catch {
					//initialDirectory will be blank
				}
			}
			else {
				saveFileDialog.InitialDirectory=PrefC.GetString(PrefName.ExportPath);
			}
			saveFileDialog.Filter="Text files(*.txt)|*.txt|Excel Files(*.xls)|*.xls|All files(*.*)|*.*";
			saveFileDialog.FilterIndex=0;
			if(saveFileDialog.ShowDialog()!=DialogResult.OK) {
				return;
			}
			filePath=saveFileDialog.FileName;
			try {
				using(StreamWriter sw=new StreamWriter(filePath,false))
				//new FileStream(,FileMode.Create,FileAccess.Write,FileShare.Read)))
				{
					GridODExport.WriteReport(sw,gridMain);
				}
			}
			catch {
				MessageBox.Show(Lan.g(this,"File in use by another program.  Close and try again."));
				return;
			}
			MessageBox.Show(Lan.g(this,"File created successfully"));
		}

		///<summary>What a row of the grid shows.</summary>
		private class PastDueRow {
			public string Patient;
			public DateTime DateLastPayment;
			public long ChargesOverdue;
			public decimal Amount;
			public long DaysOverdue;
			public string Carrier;
			public string CarrierPhone;
			///<summary>This and the clinic: of the plan's first charge.</summary>
			public long ProvNum;
			public long ClinicNum;
		}

		///<summary>Class that contains a singular payment plan and all relevant information to be displayed in the grid.
		///Pass in the payplan, patient, list of payplancharges for that payplan, list of claimprocs attached to that payplan, and insplan when callingt he constructor.</summary>
		public class PayPlanExtended {
			//passed in
			public PayPlan PayPlan;
			public List<PayPlanCharge> ListPayPlanCharges;
			public List<ClaimProc> ListClaimProcs;
			public Patient PatientCur;
			public InsPlan InsPlanCur;
			//retrieved
			public Carrier CarrierCur;
			//calculated
			public DateTime DateOldestUnpaid;
			public double AmtOverdue;
			public int NumChargesOverdue;
			public int DaysOverdue;
			public DateTime DateLastPayment;

			public PayPlanExtended(PayPlan payPlan,Patient patCur,List<PayPlanCharge> listPayPlanCharges,List<ClaimProc> listClaimProcs,InsPlan insPlan) {
				//assign passed-in values
				PayPlan=payPlan;
				if(patCur == null) {
					PatientCur=new Patient();
				}
				else {
					PatientCur=patCur;
				}
				ListPayPlanCharges=listPayPlanCharges;
				ListClaimProcs=listClaimProcs;
				if(insPlan == null) {
					InsPlanCur = new InsPlan();
				}
				else {
					InsPlanCur=insPlan;
				}
				//find carrierCur. GetCarrier uses the H List if possible.
				CarrierCur = Carriers.GetCarrier(InsPlanCur.CarrierNum);
				CalculateOverdues();
			}

			private void CalculateOverdues() {
				//calculate AmtOverdue, NumChargesOverdue, and DaysOverdue
				DateLastPayment=DateTime.MinValue;
				foreach(ClaimProc claimProcCur in ListClaimProcs) {
					if(claimProcCur.DateCP > DateLastPayment) {
						DateLastPayment = claimProcCur.DateCP;
					}
					double payAmt = claimProcCur.InsPayAmt;
					foreach(PayPlanCharge payPlanChargeCur in ListPayPlanCharges) {
						if(payAmt<=0) {
							break;
						}
						if(payAmt>=payPlanChargeCur.Interest) {
							payAmt-=payPlanChargeCur.Interest;
							payPlanChargeCur.Interest = 0;
						}
						else {
							payPlanChargeCur.Interest -= payAmt;
							payAmt=0;
						}
						if(payAmt>=payPlanChargeCur.Principal) {
							payAmt-=payPlanChargeCur.Principal;
							payPlanChargeCur.Principal = 0;
						}
						else {
							payPlanChargeCur.Principal -= payAmt;
							payAmt=0;
						}
					}
				}
				List<PayPlanCharge> listChargesOverdue=ListPayPlanCharges.Where(x => (x.ChargeDate < DateTime.Today) && (x.Principal + x.Interest > 0)).ToList();
				if(listChargesOverdue.Count>0) {
					AmtOverdue=listChargesOverdue.Sum(x => x.Principal + x.Interest);
					NumChargesOverdue=listChargesOverdue.Count;
					DateOldestUnpaid=listChargesOverdue.Min(x => x.ChargeDate);
					DaysOverdue=(DateTime.Today - DateOldestUnpaid).Days;
				}
				else {
					AmtOverdue=0;
					NumChargesOverdue=0;
					DaysOverdue=0;
				}
			}
		}

	}
}