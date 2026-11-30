// CRM-1: Setup > CRM (docs/specs/crm.md, 11.5; owner, 2026-11-29): the two refresh settings, the interval (60 seconds by default) and the minutes of
// inactivity after which refreshing stops (10 by default), so an idle computer does not keep its OpenPMS API session alive. Setup permission. Kept
// in the program's settings table (CrmRefreshSetting, package FORKSET); the values the window opens with and saves through are passed in, so the
// gallery needs no database.
// Licensed under the GNU General Public License, version 2 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Globalization;
using System.Windows.Input;
using CodeBase;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api.Comm;
using WpfControls.UI;

namespace OpenPmsDental {
	public partial class FrmCrmSettings:FrmODBase {
		private readonly int _seconds;
		private readonly int _activeMinutes;
		private readonly Func<int,int,bool> _funcSave;

		///<summary>The window on this database's settings.</summary>
		public FrmCrmSettings():this(CrmRefreshSetting.Read()) {
		}

		private FrmCrmSettings(CrmRefreshValues crmRefreshValues):this(crmRefreshValues.Seconds,crmRefreshValues.ActiveMinutes,CrmRefreshSetting.SaveBoth) {
		}

		///<summary>funcSave saves the two values and returns whether either changed.</summary>
		public FrmCrmSettings(int seconds,int activeMinutes,Func<int,int,bool> funcSave) {
			_seconds=seconds;
			_activeMinutes=activeMinutes;
			_funcSave=funcSave;
			InitializeComponent();
			Load+=FrmCrmSettings_Load;
			PreviewKeyDown+=FrmCrmSettings_PreviewKeyDown;
		}

		private void FrmCrmSettings_Load(object? sender,EventArgs e) {
			Lang.F(this);
			textRefresh.Text=_seconds.ToString(CultureInfo.CurrentCulture);
			textActive.Text=_activeMinutes.ToString(CultureInfo.CurrentCulture);
			labelHint.Text="Every workstation with the CRM refreshes its inbox count at this interval ("+CrmRefreshSetting.MinSeconds+" to "
				+CrmRefreshSetting.MaxSeconds+" seconds), and only while someone used it in the last minutes set here ("+CrmRefreshSetting.MinActiveMinutes
				+" to "+CrmRefreshSetting.MaxActiveMinutes+"), so an idle computer lets its OpenPMS API session end. A change takes effect at each "
				+"workstation's next refresh.";
			labelHint.ColorText=UiTheme.GetColorWpf(EnumUiColor.TextSecondary);
		}

		private void FrmCrmSettings_PreviewKeyDown(object sender,KeyEventArgs e) {
			if(butSave.IsAltKey(Key.S,e)) {
				butSave_Click(this,new EventArgs());
			}
			if(butCancel.IsAltKey(Key.C,e)) {
				butCancel_Click(this,new EventArgs());
			}
		}

		private void butSave_Click(object? sender,EventArgs e) {
			if(!int.TryParse(textRefresh.Text.Trim(),NumberStyles.Integer,CultureInfo.CurrentCulture,out int seconds)
				|| CrmRefreshSetting.GetProblem(seconds)!="")
			{
				MsgBox.Show(CrmRefreshSetting.GetProblem(CrmRefreshSetting.MinSeconds-1));
				return;
			}
			if(!int.TryParse(textActive.Text.Trim(),NumberStyles.Integer,CultureInfo.CurrentCulture,out int activeMinutes)
				|| CrmRefreshSetting.GetActiveMinutesProblem(activeMinutes)!="")
			{
				MsgBox.Show(CrmRefreshSetting.GetActiveMinutesProblem(CrmRefreshSetting.MinActiveMinutes-1));
				return;
			}
			try {
				_funcSave(seconds,activeMinutes);
			}
			catch(ApplicationException ex) {//no Setup on the server side, or a setting the table refuses
				MsgBox.Show(ex.Message);
				return;
			}
			IsDialogOK=true;
		}

		private void butCancel_Click(object? sender,EventArgs e) {
			IsDialogOK=false;
		}
	}
}
