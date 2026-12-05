// MAINT-API-1: Setup > OpenPMS API > Areas (docs/specs/maintenance-api.md, section 5; docs/specs/openpms-api-mode.md, section 3.1): the office's
// switch for each area of this build that can go through the OpenPMS API, turned on only while the server serves it. Security Admin. The rules
// and texts are in ApiAreaSetup; the reads and the save come in ApiAreasWindowData (fictional in the gallery).
// Licensed under the GNU General Public License, version 2 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Windows.Input;
using CodeBase;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using WpfControls.UI;

namespace OpenPmsDental {
	///<summary>What the areas window needs: the rows (the stored switches, this workstation's, and what the server serves; network, so run on a
	///background thread) and the save.</summary>
	public sealed class ApiAreasWindowData {
		public Func<List<ApiAreaRow>> FuncRead { get; set; }=() => new List<ApiAreaRow>();
		public Action<ApiArea,bool> ActionSave { get; set; }=(x,y) => throw new InvalidOperationException("Nothing to save to.");

		public static ApiAreasWindowData ForThisComputer() {
			return new ApiAreasWindowData {
				FuncRead=() => {
					List<ApiArea>? listAreasServed=null;
					try {
						SystemCapabilities? systemCapabilities=ApiConnection.GetCapabilitiesOpening();
						if(systemCapabilities!=null && ApiRouting.IsApiVersionSupported(systemCapabilities.ApiVersion)) {
							listAreasServed=ApiRouting.GetAreasServed(systemCapabilities);
						}
					}
					catch(ApiException ex) {
						ApiLog.Write("Setup > OpenPMS API > Areas: the capabilities could not be read ("+ex.Code+").");
					}
					return ApiAreaSetup.GetRows(ApiAreaSetup.ReadStored(),ApiConnection.GetAreaSwitches(),listAreasServed);
				},
				ActionSave=ApiAreaSetup.Save,
			};
		}
	}

	public partial class FrmApiAreas:FrmODBase {
		private readonly ApiAreasWindowData _apiAreasWindowData;
		private List<ApiAreaRow> _listApiAreaRows=new List<ApiAreaRow>();

		public FrmApiAreas(ApiAreasWindowData apiAreasWindowData) {
			_apiAreasWindowData=apiAreasWindowData;
			InitializeComponent();
			Load+=FrmApiAreas_Load;
			Shown+=FrmApiAreas_Shown;
			PreviewKeyDown+=FrmApiAreas_PreviewKeyDown;
		}

		private void FrmApiAreas_Load(object? sender,EventArgs e) {
			Lang.F(this);
			labelIntro.ColorText=UiTheme.GetColorWpf(EnumUiColor.TextSecondary);
			labelWarning.ColorText=UiTheme.GetColorWpf(EnumUiColor.Warning);
			labelStatus.ColorText=UiTheme.GetColorWpf(EnumUiColor.TextSecondary);
			gridAreas.BeginUpdate();
			gridAreas.Columns.Clear();
			gridAreas.Columns.Add(new GridColumn(Lang.g(this,"Area"),160));
			gridAreas.Columns.Add(new GridColumn(Lang.g(this,"Served by the OpenPMS API"),250));
			gridAreas.Columns.Add(new GridColumn(Lang.g(this,"Uses the API"),150));
			gridAreas.EndUpdate();
			labelStatus.Text=Lang.g(this,"Asking the OpenPMS API...");
			SetBusy(true);
		}

		private async void FrmApiAreas_Shown(object? sender,EventArgs e) {
			await ReadAsync();
		}

		private async System.Threading.Tasks.Task ReadAsync() {
			SetBusy(true);
			try {
				List<ApiAreaRow> listApiAreaRows=await System.Threading.Tasks.Task.Run(_apiAreasWindowData.FuncRead);
				ShowRows(listApiAreaRows);
			}
			catch(Exception ex) when(!(ex is OutOfMemoryException)) {
				ApiLog.Write("Setup > OpenPMS API > Areas could not be read: "+ex.GetType().Name);
				labelStatus.Text=Lang.g(this,"The areas could not be read:")+" "+ex.Message;
				labelStatus.ColorText=UiTheme.GetColorWpf(EnumUiColor.Danger);
			}
			finally {
				SetBusy(false);
			}
		}

		///<summary>Fills the grid (the gallery shows its states this way).</summary>
		public void ShowRows(List<ApiAreaRow> listApiAreaRows) {
			_listApiAreaRows=listApiAreaRows;
			int indexSelected=Math.Max(0,gridAreas.GetSelectedIndex());
			gridAreas.BeginUpdate();
			gridAreas.ListGridRows.Clear();
			foreach(ApiAreaRow apiAreaRow in listApiAreaRows) {
				GridRow gridRow=new GridRow();
				gridRow.Cells.Add(apiAreaRow.AreaName);
				gridRow.Cells.Add(ApiAreaSetup.GetServedText(apiAreaRow));
				gridRow.Cells.Add(ApiAreaSetup.GetSwitchText(apiAreaRow));
				gridRow.Tag=apiAreaRow;
				gridAreas.ListGridRows.Add(gridRow);
			}
			gridAreas.EndUpdate();
			if(listApiAreaRows.Count>0) {
				gridAreas.SetSelected(Math.Min(indexSelected,listApiAreaRows.Count-1));
			}
			labelStatus.Text="";
			labelStatus.ColorText=UiTheme.GetColorWpf(EnumUiColor.TextSecondary);
			SetBusy(false);
		}

		private void SetBusy(bool isBusy) {
			butTurnOn.IsEnabled=!isBusy;
			butTurnOff.IsEnabled=!isBusy;
		}

		private void FrmApiAreas_PreviewKeyDown(object sender,KeyEventArgs e) {
			if(butTurnOn.IsAltKey(Key.N,e)) {
				butTurnOn_Click(this,EventArgs.Empty);
			}
			if(butTurnOff.IsAltKey(Key.F,e)) {
				butTurnOff_Click(this,EventArgs.Empty);
			}
			if(butClose.IsAltKey(Key.C,e)) {
				butClose_Click(this,EventArgs.Empty);
			}
		}

		private ApiAreaRow? GetSelectedRow() {
			ApiAreaRow? apiAreaRow=gridAreas.SelectedTag<ApiAreaRow>();
			if(apiAreaRow==null) {
				MsgBox.Show(this,"Please select an area first.");
			}
			return apiAreaRow;
		}

		private async void butTurnOn_Click(object? sender,EventArgs e) {
			try {
				ApiAreaRow? apiAreaRow=GetSelectedRow();
				if(apiAreaRow==null) {
					return;
				}
				string problem=ApiAreaSetup.GetTurnOnProblem(apiAreaRow);
				if(problem!="") {
					MsgBox.Show(this,problem);
					return;
				}
				if(!MsgBox.Show(this,MsgBoxButtons.YesNo,ApiAreaSetup.GetTurnOnQuestion(apiAreaRow))) {
					return;
				}
				await SaveAsync(apiAreaRow.ApiArea,true);
			}
			catch(Exception ex) when(!(ex is OutOfMemoryException)) {
				ApiLog.Write("Setup > OpenPMS API > Areas: turning an area on failed: "+ex.GetType().Name);
				MsgBox.Show(this,ex.Message);
			}
		}

		private async void butTurnOff_Click(object? sender,EventArgs e) {
			try {
				ApiAreaRow? apiAreaRow=GetSelectedRow();
				if(apiAreaRow==null) {
					return;
				}
				if(!apiAreaRow.IsOn) {
					MsgBox.Show(this,apiAreaRow.AreaName+" "+Lang.g(this,"does not use the OpenPMS API."));
					return;
				}
				if(!MsgBox.Show(this,MsgBoxButtons.YesNo,ApiAreaSetup.GetTurnOffQuestion(apiAreaRow))) {
					return;
				}
				await SaveAsync(apiAreaRow.ApiArea,false);
			}
			catch(Exception ex) when(!(ex is OutOfMemoryException)) {
				ApiLog.Write("Setup > OpenPMS API > Areas: turning an area off failed: "+ex.GetType().Name);
				MsgBox.Show(this,ex.Message);
			}
		}

		private async System.Threading.Tasks.Task SaveAsync(ApiArea apiArea,bool isOn) {
			try {
				_apiAreasWindowData.ActionSave(apiArea,isOn);
			}
			catch(ApplicationException ex) {
				MsgBox.Show(this,ex.Message);
				return;
			}
			await ReadAsync();
		}

		private void butClose_Click(object? sender,EventArgs e) {
			Close();
		}
	}
}
