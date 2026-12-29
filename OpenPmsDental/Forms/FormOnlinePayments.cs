using System;
using System.Collections.Generic;
using System.Data;
using System.Drawing;
using System.Linq;
using System.Text;
using System.Windows.Forms;
using OpenPmsDental.UI;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api.Ledger;
using CodeBase;

namespace OpenPmsDental {
	public partial class FormOnlinePayments:FormODBase {
		private List<Payment> _listPayments;
		private List<Clinic> _listClinics;
		private Dictionary<long,string> _dictPatientNames;
		///<summary>READS-PAYMENTS: null while the list is read from the database.</summary>
		private ApiListWindow<List<LedgerListItem<Payment>>> _apiList;

		public FormOnlinePayments() {
			InitializeComponent();
			InitializeLayoutManager();
			Lan.F(this);
		}

		private void FormPendingOnlinePayments_Load(object sender,EventArgs e) {
			if(PrefC.HasClinicsEnabled) {
				FillClinics();
			}
			else {
				comboClinic.Visible=false;
				labelClinic.Visible=false;
			}
			FillProcessStatus();
			FillPaymentSource();
			dateStart.Value=DateTime.Today.AddDays(-30);
			RefreshPayments();
		}

		private void butRefresh_Click(object sender,EventArgs e) {
			_apiList?.Forget();
			RefreshPayments();
		}

		private void RefreshPayments() {
			List<ProcessStat> listProcessStatuses = comboProcessStatus.GetListSelected<ProcessStat>();
			List<CreditCardSource> listCreditCardSources = comboPaymentSource.GetListSelected<CreditCardSource>();
			if(LedgerL.IsReadThroughApi) {
				if(_apiList==null) {
					_apiList=new ApiListWindow<List<LedgerListItem<Payment>>>(gridMain,LayoutManager,"Online Payments",LedgerLists.ReadOnlinePayments,ShowList,
						() => ShowList(new List<LedgerListItem<Payment>>()),x => ((Payment)gridMain.ListGridRows[x].Tag).PayNum);
				}
				_apiList.Ask(LedgerLists.AskOnlinePayments(dateStart.Value,dateEnd.Value,listProcessStatuses,listCreditCardSources));
				if(_apiList.State==ScreenLoadState.Shown) {
					_apiList.Redraw();//for the clinic, which is chosen here
				}
				return;
			}
			_listPayments=Payments.GetPaymentsUsingFilters(Clinics.GetClinicNumsOfAll(Security.CurUser),dateStart.Value,dateEnd.Value,listProcessStatuses,listCreditCardSources);
			_dictPatientNames=Patients.GetMultPats(_listPayments.Select(x => x.PatNum).ToList()).GroupBy(x => x.PatNum).ToDictionary(x => x.Key,x => x.First().GetNameLFnoPref());
			FillGrid();
		}

		private void ShowList(List<LedgerListItem<Payment>> listItems) {
			_listPayments=listItems.Select(x => x.Row).ToList();
			_dictPatientNames=listItems.Where(x => x.PatientName!=null).GroupBy(x => x.Row.PatNum).ToDictionary(x => x.Key,x => x.First().PatientName);
			FillGrid();
		}

		private string GetPatientName(long patNum) {
			return _dictPatientNames.TryGetValue(patNum,out string patientName) ? patientName : Lan.g(this,"UNKNOWN");
		}

		private void FillGrid() {
			List<Payment> listPaymentsClinic=new List<Payment>();
			if(PrefC.HasClinicsEnabled && comboClinic.SelectedIndex!=0) {//Not 'All' selected
				if(Security.CurUser.ClinicIsRestricted) {
					long clinicNum=_listClinics[comboClinic.SelectedIndex-1].ClinicNum;//Minus 1 for 'All'
					listPaymentsClinic=_listPayments.FindAll(x => x.ClinicNum==clinicNum);
				}
				else {
					if(comboClinic.SelectedIndex==1) {//'Unassigned' selected
						listPaymentsClinic=_listPayments.FindAll(x => x.ClinicNum==0);
					}
					else if(comboClinic.SelectedIndex>1) {
						long clinicNum=_listClinics[comboClinic.SelectedIndex-2].ClinicNum;//Minus 2 for 'All' and 'Unassigned'
						listPaymentsClinic=_listPayments.FindAll(x => x.ClinicNum==clinicNum);
					}
				}
			}
			else {
				listPaymentsClinic=_listPayments;//Use all clinics
			}
			listPaymentsClinic=listPaymentsClinic.OrderBy(x => Clinics.GetAbbr(x.ClinicNum))
				.ThenBy(x => x.PayDate)
				.ThenBy(x => GetPatientName(x.PatNum)).ToList();
			gridMain.BeginUpdate();
			gridMain.Columns.Clear();
			GridColumn col;
			if(PrefC.HasClinicsEnabled) {
				col=new GridColumn(Lan.g(this,"Clinic"),100);
				gridMain.Columns.Add(col);
			}
			col=new GridColumn(Lan.g(this,"Patient"),110);
			gridMain.Columns.Add(col);
			col=new GridColumn(Lan.g(this,"Date"),70);
			gridMain.Columns.Add(col);
			col=new GridColumn(Lan.g(this,"Amount"),70,HorizontalAlignment.Right);
			gridMain.Columns.Add(col);
			col=new GridColumn(Lan.g(this,"Note"),200);
			gridMain.Columns.Add(col);
			gridMain.ListGridRows.Clear();
			GridRow row;
			foreach(Payment pay in listPaymentsClinic) {
				row=new GridRow();
				if(PrefC.HasClinicsEnabled) {
					string clinicAbbr=Clinics.GetAbbr(pay.ClinicNum);
					row.Cells.Add(clinicAbbr=="" ? Lan.g(this,"Unassigned") : clinicAbbr);
				}
				row.Cells.Add(GetPatientName(pay.PatNum));
				row.Cells.Add(pay.PayDate.ToShortDateString());
				row.Cells.Add(pay.PayAmt.ToStringNetFx("F"));
				row.Cells.Add(pay.PayNote);
				row.Tag=pay;
				gridMain.ListGridRows.Add(row);
			}
			gridMain.EndUpdate();
		}

		public void FillClinics() {
			_listClinics=Clinics.GetForUserod(Security.CurUser);
			comboClinic.Items.Add(Lan.g(this,"All"));
			comboClinic.SelectedIndex=0;
			int offset=1;
			if(!Security.CurUser.ClinicIsRestricted) {
				comboClinic.Items.Add(Lan.g(this,"Unassigned"));
				offset++;
			}
			_listClinics.ForEach(x => comboClinic.Items.Add(x.Abbr));
			comboClinic.SelectedIndex=_listClinics.FindIndex(x => x.ClinicNum==Clinics.ClinicNum)+offset;
			if(comboClinic.SelectedIndex-offset==-1) {
				comboClinic.SelectedIndex=0;
			}
		}

		public void FillProcessStatus() {
			comboProcessStatus.IncludeAll=true;
			comboProcessStatus.Items.AddEnums<ProcessStat>();
			comboProcessStatus.SelectedIndex=(int)ProcessStat.OnlinePending;
		}

		public void FillPaymentSource() {
			comboPaymentSource.IncludeAll=true;
			//Adding only online payment sources to combobox
			List<CreditCardSource> onlinePaymentSources=CreditCards.GetCreditCardSourcesForOnlinePayments();
			comboPaymentSource.Items.AddListEnum<CreditCardSource>(onlinePaymentSources);
			comboPaymentSource.IsAllSelected=true;
		}

		private void gridMain_MouseDown(object sender,MouseEventArgs e) {
			if(e.Button==MouseButtons.Right) {
				gridMain.SetAll(false);
			}
		}

		private void gridMain_CellDoubleClick(object sender,ODGridClickEventArgs e) {
			Payment pay=(Payment)gridMain.ListGridRows[e.Row].Tag;
			if(_apiList!=null) {
				pay=Payments.GetPayment(pay.PayNum);//the list has only what it shows
				if(pay==null) {
					MsgBox.Show(this,"This payment no longer exists.");
					return;
				}
			}
			Patient pat=Patients.GetPat(pay.PatNum);
			Family fam=Patients.GetFamily(pat.PatNum);
			using FormPayment FormP=new FormPayment(pat,fam,pay,false);
			using(_apiList?.Saves()) {//its answer brings the list
				FormP.ShowDialog();
			}
			if(_apiList==null) {
				RefreshPayments();
			}
		}

		private void menuItemGoTo_Click(object sender,EventArgs e) {
			if(gridMain.SelectedIndices.Length==0) {
				MsgBox.Show(this,"Please select one payment first.");
				return;
			}
			long patNum=((Payment)gridMain.ListGridRows[gridMain.SelectedIndices[0]].Tag).PatNum;
			GlobalFormOpenDental.PatientSelected(Patients.GetPat(patNum),false);
			GlobalFormOpenDental.GoToModule(EnumModuleType.Account,patNum:0);
		}

	}
}