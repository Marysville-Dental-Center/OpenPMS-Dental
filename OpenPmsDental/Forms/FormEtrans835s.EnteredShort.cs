// The list of ERAs, of the finalized ones only those with money on no claim (docs/specs/era-typed-before.md): a row for each claim on which less stands than its ERAs pay. Staff look at each, and enter what is missing in the claim
// or say that it is right as it is. Only with an OpenPMS API that lists them (feature EnteredShort).
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.Linq;
using System.Windows.Forms;
using CodeBase;
using OpenPmsDental.UI;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.ClaimsArea;

namespace OpenPmsDental {
	public partial class FormEtrans835s {
		///<summary>The list begins with so many months; for more, staff choose an earlier day.</summary>
		private const int MONTHS_SHORT=24;
		///<summary>Null: the API does not list them.</summary>
		private UI.CheckBox? _checkShort;
		private UI.Button? _butShortEra;
		private UI.Button? _butShortSettle;
		private System.Windows.Forms.Label? _labelShort;
		///<summary>The days before the choice was made, which come back with the other ERAs.</summary>
		private DateTime _dateFromBeforeShort;
		private DateTime _dateToBeforeShort;

		private bool IsShort => _checkShort?.Checked==true;

		///<summary>A line of its own below the filter by status, and two buttons beside the others below the list. Before the window is shown.</summary>
		private void Short_AddControls() {
			if(!InsurancePaymentReads.IsOn() || !EnteredShort.IsServed()) {
				return;
			}
			_checkShort=new UI.CheckBox { Name="checkShort",Text=Lan.g(this,"Finalized, with money on no claim"),Font=checkAutomatableCarriersOnly.Font,//follows the zoom
				Bounds=new Rectangle(checkAutomatableCarriersOnly.Left,checkAutomatableCarriersOnly.Bottom,LayoutManager.Scale(230),checkAutomatableCarriersOnly.Height) };
			_checkShort.CheckedChanged+=(sender,e) => Short_Changed();
			LayoutManager.Add(_checkShort,this);
			int top=_checkShort.Bottom+LayoutManager.Scale(3);
			LayoutManager.Move(gridMain,new Rectangle(gridMain.Left,top,gridMain.Width,gridMain.Bottom-top));
			_butShortEra=Short_AddButton("butShortEra",Lan.g(this,"Open ERA"),butDeletedEras.Right+LayoutManager.Scale(6),90);
			_butShortEra.Click+=(sender,e) => Short_OpenEra();
			_butShortSettle=Short_AddButton("butShortSettle","",_butShortEra.Right+LayoutManager.Scale(6),110);
			_butShortSettle.Click+=(sender,e) => Short_Settle();
			gridMain.SelectionCommitted+=(sender,e) => Short_ShowButtons();
			Short_ShowButtons();
		}

		private UI.Button Short_AddButton(string name,string text,int left,int width) {
			UI.Button button=new UI.Button { Name=name,Text=text,Font=butDeletedEras.Font,Anchor=butDeletedEras.Anchor,Bounds=new Rectangle(left,butDeletedEras.Top,LayoutManager.Scale(width),butDeletedEras.Height) };
			LayoutManager.Add(button,this);
			return button;
		}

		private void Short_ShowButtons() {
			if(_butShortEra==null || _butShortSettle==null) {
				return;
			}
			_butShortEra.Visible=IsShort;
			_butShortSettle.Visible=IsShort;
			_butShortSettle.Text=Short_GetSelected()?.Claim.Settled!=null ? Lan.g(this,"Count Again") : Lan.g(this,"Right as It Is");
		}

		///<summary>Of the finalized ones the API asks no status, so that cannot be chosen meanwhile.</summary>
		private void Short_Changed() {
			listStatus.Enabled=!IsShort;
			checkShowFinalizedOnly.Enabled=!IsShort;
			if(IsShort) {
				_dateFromBeforeShort=dateRangePicker.GetDateTimeFrom();
				_dateToBeforeShort=dateRangePicker.GetDateTimeTo();
				dateRangePicker.SetDateTimeTo(DateTime.Today);
				dateRangePicker.SetDateTimeFrom(DateTime.Today.AddMonths(-MONTHS_SHORT));
			}
			else {
				dateRangePicker.SetDateTimeTo(_dateToBeforeShort);
				dateRangePicker.SetDateTimeFrom(_dateFromBeforeShort);
			}
			FilterAndFillGrid();
		}

		///<summary>What stands above the list. "": nothing.</summary>
		private void Short_ShowText(string text) {
			if(_labelShort!=null && _labelShort.Text!=text) {
				int top=_labelShort.Top;
				_labelShort.Dispose();//leaves the window too
				_labelShort=null;
				LayoutManager.Move(gridMain,new Rectangle(gridMain.Left,top,gridMain.Width,gridMain.Bottom-top));
			}
			_labelShort??=NoticeStrip.Show(LayoutManager,gridMain,"labelShort",text);
		}

		private void Short_DrawGrid(EraListRows eraListRows) {
			gridMain.BeginUpdate();
			gridMain.Columns.Clear();
			gridMain.Columns.Add(new GridColumn(Lan.g("TableEtrans835s","Patient Name"),170));
			gridMain.Columns.Add(new GridColumn(Lan.g("TableEtrans835s","Carrier Name"),160));
			gridMain.Columns.Add(new GridColumn(Lan.g("TableEtrans835s","Service"),80,GridSortingStrategy.DateParse));
			gridMain.Columns.Add(new GridColumn(Lan.g("TableEtrans835s","ERA Date"),80,GridSortingStrategy.DateParse));
			gridMain.Columns.Add(new GridColumn(Lan.g("TableEtrans835s","ERAs Pay"),80,GridSortingStrategy.AmountParse));
			gridMain.Columns.Add(new GridColumn(Lan.g("TableEtrans835s","On Claim"),80,GridSortingStrategy.AmountParse));
			gridMain.Columns.Add(new GridColumn(Lan.g("TableEtrans835s","Missing"),80,GridSortingStrategy.AmountParse));
			gridMain.Columns.Add(new GridColumn(Lan.g("TableEtrans835s","Note"),250) { IsWidthDynamic=true });
			gridMain.ListGridRows.Clear();
			foreach(EraShortRow eraShortRow in eraListRows.ListShort) {
				EraShortClaim eraShortClaim=eraShortRow.Claim;
				GridRow row=new GridRow();
				row.Cells.Add(eraShortClaim.PatName);
				row.Cells.Add(eraShortRow.CarrierName);
				row.Cells.Add(eraShortClaim.DateService==null ? "" : eraShortClaim.DateService.Value.ToDateTime(TimeOnly.MinValue).ToShortDateString());
				row.Cells.Add(eraShortRow.Etrans.DateTimeTrans.ToShortDateString());
				row.Cells.Add(eraShortClaim.ErasPay.ToString("F"));
				row.Cells.Add(eraShortClaim.Entered.ToString("F"));
				row.Cells.Add(eraShortClaim.Missing.ToString("F"));
				string settled=eraShortRow.GetTextSettled();
				row.Cells.Add(settled=="" ? EnteredShort.GetTextKind(eraShortClaim) : settled);
				row.Tag=eraShortRow;
				gridMain.ListGridRows.Add(row);
			}
			gridMain.EndUpdate();
		}

		///<summary>An answer for either question: the question decides, since the choice may have changed while it came.</summary>
		private void Short_Draw(EraListRows eraListRows) {
			Short_ShowText(eraListRows.SumsShort?.GetText()??"");
			if(eraListRows.SumsShort==null) {
				DrawGrid(eraListRows.Data,PrefC.GetBool(PrefName.EraShowStatusAndClinic));
				_listKeysShown=eraListRows.Data.ListEtrans.Select(x => x.EtransNum).ToList();
			}
			else {
				Short_DrawGrid(eraListRows);
				_listKeysShown=eraListRows.ListShort.Select(x => -x.Claim.ClaimNum).ToList();//no ERA's number
			}
			Short_ShowButtons();
		}

		private EraShortRow? Short_GetSelected() {
			int index=gridMain.GetSelectedIndex();
			return index<0 ? null : gridMain.ListGridRows[index].Tag as EraShortRow;
		}

		private EraShortRow? Short_GetSelectedOrSay() {
			EraShortRow? eraShortRow=Short_GetSelected();
			if(eraShortRow==null) {
				MsgBox.Show(this,"Please select a claim first.");
			}
			return eraShortRow;
		}

		private void Short_OpenEra() {
			EraShortRow? eraShortRow=Short_GetSelectedOrSay();
			if(eraShortRow!=null) {
				EtransL.ViewFormForEra(eraShortRow.Etrans,this);
			}
		}

		private void Short_OpenClaim(EraShortRow eraShortRow) {
			if(!Security.IsAuthorized(EnumPermType.ClaimView)) {
				return;
			}
			using(ApiSaveScope.For(_readsPagedGrid?.Saved)) {
				using FormClaimEdit? formClaimEdit=ClaimEditL.TryMake(this,eraShortRow.Claim.ClaimNum);
				formClaimEdit?.ShowDialog();//what is saved there is read into the list again, which keeps its place
			}
		}

		private void Short_Settle() {
			EraShortRow? eraShortRow=Short_GetSelectedOrSay();
			if(eraShortRow==null || !Security.IsAuthorized(EnumPermType.InsPayCreate)) {
				return;
			}
			EraShortClaim eraShortClaim=eraShortRow.Claim;
			bool isSettling=eraShortClaim.Settled==null;
			string question=isSettling ? string.Format(Lan.g(this,"{0} has {1} less on this claim than its ERAs pay. Is that right, and nothing more to be entered?"),eraShortClaim.PatName,eraShortClaim.Missing.ToString("F"))
				: string.Format(Lan.g(this,"The claim of {0} will be counted again, with {1} missing. Continue?"),eraShortClaim.PatName,eraShortClaim.Missing.ToString("F"));
			if(MessageBox.Show(this,question,"",MessageBoxButtons.YesNo,MessageBoxIcon.None,MessageBoxDefaultButton.Button2)!=DialogResult.Yes) {
				return;
			}
			long etransNum=eraShortRow.Etrans.EtransNum;
			try {
				using(ApiSaveScope.For(_readsPagedGrid?.Saved)) {
					ClaimL.RunWaiting(Lan.g(this,"Saving..."),false,null,() => ApiClaims.SettleEraClaim(etransNum,eraShortClaim.ClaimNum,isSettling ? eraShortClaim.Missing : (decimal?)null));
				}
			}
			catch(ApiException ex) {
				ApiLog.Write("ERA: calling claim "+eraShortClaim.ClaimNum.ToString(CultureInfo.InvariantCulture)+" of etrans "+etransNum.ToString(CultureInfo.InvariantCulture)+" right, or not, was refused: "+ex.ToLogLine());
				MessageBox.Show(this,ClaimsAreaRouted.GetUserText(ex));
				FilterAndFillGrid();//the claim is another than the one shown
			}
		}
	}
}
