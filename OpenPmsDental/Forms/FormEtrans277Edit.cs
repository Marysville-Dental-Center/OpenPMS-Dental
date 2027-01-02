using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Data;
using System.Drawing;
using System.Drawing.Printing;
using System.Text;
using System.Windows.Forms;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api.ClaimsArea;
using OpenPmsDental.UI;
using CodeBase;

namespace OpenPmsDental {
	public partial class FormEtrans277Edit:FormODBase {

		public Etrans EtransCur;
		private string _msgText;
		private MessageShown _messageShown;
		private X277 _x277;

		public FormEtrans277Edit() {
			InitializeComponent();
			InitializeLayoutManager();
			Lan.F(this);
		}

		private void FormEtrans277Edit_Load(object sender,EventArgs e) {
			if(ClaimReads.IsOn()) {//READS-RD6
				long etransNum=EtransCur.EtransNum;
				ApiWindowRead.Open(this,LayoutManager,() => EtransEditReads.Read(etransNum)??throw EtransEditReads.MakeGone(),etransEditRead => {
					_msgText=etransEditRead.Etrans.MessageText;
					FillWindow();
				},apiException => {
					TaskSideWindows.TellNoAnswer(this,apiException,EtransEditReads.TextGone);
					DialogResult=DialogResult.Cancel;
				});
				return;
			}
			_msgText=EtransMessageTexts.GetMessageText(EtransCur.EtransMessageTextNum);
			FillWindow();
		}

		private void FillWindow() {
			try {
				_x277=new X277(_msgText);
			}
			catch(Exception ex) {
				MessageBox.Show(Lan.g(this,"Claim Status Response not valid.  An error occurred while loading: ")+"\r\n"+ex.Message);
				DialogResult=DialogResult.Cancel;
				return;
			}
			FillHeader();
			FillGrid();
		}

		///<summary>The grid fits its columns to a new size by itself, but not the heights of its rows. At the window's own resize the grid still has its old size.</summary>
		private void gridMain_SizeChanged(object sender,EventArgs e) {
			//Also called before FormEtrans277Edit_Load(): there is nothing to fill in yet.
			if(_x277==null) {
				return;
			}
			FillGrid();
		}

		private void FillHeader() {
			//Set the title of the window to include he reponding entity type and name (i.e. payor delta, clearinghouse emdeon, etc...)
			Text+=_x277.GetInformationSources();
			//Fill the textboxes in the upper portion of the window.
			textReceiptDate.Text=_x277.GetInformationSourceReceiptDateShown();
			textProcessDate.Text=_x277.GetInformationSourceProcessDateShown();
			//textQuantityAccepted.Text=x277.GetQuantityAccepted().ToString();
			//textQuantityRejected.Text=x277.GetQuantityRejected().ToString();
			//textAmountAccepted.Text=x277.GetAmountAccepted().ToString("F");
			//textAmountRejected.Text=x277.GetAmountRejected().ToString("F");
		}

		private void FillGrid() {
			int numAccepted=0;
			int numRejected=0;
			decimal amountAccepted=0;
			decimal amountRejected=0;
			List<string> listClaimTrackingNumbers=_x277.GetClaimTrackingNumbers();
			//bool showInstBillType=false;
			bool showServiceDateRange=false;
			for(int i=0;i<listClaimTrackingNumbers.Count;i++) {
				string[] stringArrayClaimInfo=_x277.GetClaimInfo(i);
				//if(claimInfo[5]!="") { //institutional type of bill
				//  showInstBillType=true;
				//}
				if(stringArrayClaimInfo[7]!="") {//service date end
					showServiceDateRange=true;
				}
			}
			gridMain.BeginUpdate();
			gridMain.Columns.Clear();
			GridColumn col;
			if(showServiceDateRange) {
				const int serviceDateFromWidth=94;
				col=new GridColumn(Lan.g(this,"ServDateFrom"),serviceDateFromWidth,HorizontalAlignment.Center);
				gridMain.Columns.Add(col);
				const int serviceDateToWidth=80;
				col=new GridColumn(Lan.g(this,"ServDateTo"),serviceDateToWidth,HorizontalAlignment.Center);
				gridMain.Columns.Add(col);
			}
			else {
				const int serviceDateWidth=80;
				col=new GridColumn(Lan.g(this,"ServiceDate"),serviceDateWidth,HorizontalAlignment.Center);
				gridMain.Columns.Add(col);
			}
			const int amountWidth=80;
			col=new GridColumn(Lan.g(this,"Amount"),amountWidth,HorizontalAlignment.Center);
			gridMain.Columns.Add(col);
			const int statusWidth=66;
			col=new GridColumn(Lan.g(this,"Status"),statusWidth,HorizontalAlignment.Center);
			gridMain.Columns.Add(col);
			const int lnameWidth=150;
			const int fnameWidth=100;
			const int claimIdWidth=100;
			const int payorControlNumWidth=126;
			col=new GridColumn(Lan.g(this,"Reason"),200);
			col.IsWidthDynamic=true;//what the others leave, at every zoom
			gridMain.Columns.Add(col);
			col=new GridColumn(Lan.g(this,"LName"),lnameWidth);
			gridMain.Columns.Add(col);
			col=new GridColumn(Lan.g(this,"FName"),fnameWidth);
			gridMain.Columns.Add(col);
			col=new GridColumn(Lan.g(this,"ClaimIdentifier"),claimIdWidth);
			gridMain.Columns.Add(col);
			col=new GridColumn(Lan.g(this,"PayorControlNum"),payorControlNumWidth);
			gridMain.Columns.Add(col);
			gridMain.ListGridRows.Clear();
			for(int i=0;i<listClaimTrackingNumbers.Count;i++) {
				string[] stringArrayClaimInfo=_x277.GetClaimInfo(i);
			  GridRow row=new GridRow();
				row.Cells.Add(new GridCell(stringArrayClaimInfo[6]));//service date start
				if(showServiceDateRange) {					
					row.Cells.Add(new GridCell(stringArrayClaimInfo[7]));//service date end
				}
				decimal claimAmount=_x277.GetClaimAmount(i);
				if(stringArrayClaimInfo[3]=="A") {
					numAccepted++;
					amountAccepted+=claimAmount;
				}
				else if(stringArrayClaimInfo[3]=="R") {
					numRejected++;
					amountRejected+=claimAmount;
				}
				row.Cells.Add(new GridCell(claimAmount.ToString("F")));//amount
				row.Cells.Add(new GridCell(_x277.GetStatusShown(i)));//status
				row.Cells.Add(new GridCell(stringArrayClaimInfo[8]));//reason
				row.Cells.Add(new GridCell(stringArrayClaimInfo[0]));//lname
				row.Cells.Add(new GridCell(stringArrayClaimInfo[1]));//fname
				row.Cells.Add(new GridCell(listClaimTrackingNumbers[i]));//claim identifier
				row.Cells.Add(new GridCell(stringArrayClaimInfo[4]));//payor control number
			  gridMain.ListGridRows.Add(row);
			}			
			gridMain.EndUpdate();
			textQuantityAccepted.Text=numAccepted.ToString();
			textQuantityRejected.Text=numRejected.ToString();
			textAmountAccepted.Text=amountAccepted.ToString("F");
			textAmountRejected.Text=amountRejected.ToString("F");
		}

		private void butRawMessage_Click(object sender,EventArgs e) {
			long etransNum=EtransCur.EtransNum;
			_messageShown??=new MessageShown(_msgText,EtransCur,funcReadForPrint:ClaimReads.IsOn() ? () => EtransEditReads.ReadForPrint(etransNum).Etrans.MessageText : (Func<string>)null,
				isAsItCame:ClaimReads.IsOn());
			_messageShown.Open(this);
		}
		
	}
}