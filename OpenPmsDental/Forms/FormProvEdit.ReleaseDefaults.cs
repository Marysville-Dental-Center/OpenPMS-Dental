// SREL-2 (docs/specs/scheduling-releases.md, sections 2 and 5): on a computer with an OpenPMS API address the provider's window has an Online
// Scheduling tab, the group "Online scheduling releases" in it (UserControlReleaseDefaults): the provider's defaults for scheduling releases, one set
// (SREL-3) written into every online booking rule set that covers the provider. They are saved with the window's Save, before the provider: a refusal
// keeps the window open with nothing of the provider saved. Saving them needs Patient Services Setup, checked first, only when there is something to
// write; the provider's own save is as it was.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System.Collections.Generic;
using System.Linq;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.Scheduling;

namespace OpenPmsDental {
	public partial class FormProvEdit {
		private UI.TabPage? _tabPageReleaseDefaults;
		private UserControlReleaseDefaults? _userControlReleaseDefaults;

		///<summary>In Load: the tab, with an API address and a provider not deleted; then the rule sets are read in the background.</summary>
		private void ReleaseDefaults_Load() {
			if(!SchedulingReleaseRulesLogic.IsProviderTabShown(ApiConnection.GetAddress()!=null,ProviderCur.ProvStatus==ProviderStatus.Deleted)) {
				return;
			}
			ReleaseDefaults_MakeTab();
			bool hasClinics=PrefC.HasClinicsEnabled;
			List<long> listClinicNumsProv=new List<long>();
			List<ApiSettingChoice> listClinics=new List<ApiSettingChoice>();
			if(hasClinics) {
				listClinicNumsProv=ProviderClinicLinks.GetForProvider(ProviderCur.ProvNum).Select(x => x.ClinicNum).ToList();
				listClinics=Clinics.GetDeepCopy().Select(x => new ApiSettingChoice(x.ClinicNum,x.Abbr,x.IsHidden)).ToList();
			}
			_userControlReleaseDefaults!.Init(ProviderCur.IsNew ? 0 : ProviderCur.ProvNum,hasClinics,listClinicNumsProv,listClinics,
				Operatories.GetDeepCopy(isShort:true));
			_userControlReleaseDefaults.LoadFromApiAsync();
		}

		///<summary>Adds the Online Scheduling tab after the window's tabs, the group docked in it. Also called by the gallery (no Load).</summary>
		private void ReleaseDefaults_MakeTab() {
			_tabPageReleaseDefaults=new UI.TabPage();
			_tabPageReleaseDefaults.Name="tabReleaseDefaults";
			_tabPageReleaseDefaults.Text=Lan.g(this,"Online Scheduling");
			LayoutManager.Add(_tabPageReleaseDefaults,tabControlProvider);
			_userControlReleaseDefaults=new UserControlReleaseDefaults();
			_userControlReleaseDefaults.Name="userControlReleaseDefaults";
			_userControlReleaseDefaults.Dock=System.Windows.Forms.DockStyle.Fill;
			_userControlReleaseDefaults.AutoScroll=true;//UI-12: a page taller than its area scrolls; nothing is cut
			LayoutManager.AddUnscaled(_userControlReleaseDefaults,_tabPageReleaseDefaults);
			LayoutManager.LayoutControlBoundsAndFonts(_tabPageReleaseDefaults);
		}

		///<summary>In Save, before the provider is written: false, with the reason shown and the tab selected, when the defaults typed cannot be sent,
		///the user lacks Patient Services Setup, or the API refuses them; the provider is not saved then.</summary>
		private bool ReleaseDefaults_Save() {
			if(_userControlReleaseDefaults==null || !_userControlReleaseDefaults.IsChanged()) {
				return true;
			}
			string problem=_userControlReleaseDefaults.Check();
			if(problem=="") {
				problem=SchedulingReleaseRulesLogic.GetPresetMissingPermission(x => Security.IsAuthorized(x,suppressMessage:true));
			}
			if(problem!="") {
				tabControlProvider.SelectedTab=_tabPageReleaseDefaults;
				System.Windows.Forms.MessageBox.Show(this,problem,Lan.g(this,"Online Scheduling"));
				return false;
			}
			if(_userControlReleaseDefaults.Save()) {
				return true;
			}
			tabControlProvider.SelectedTab=_tabPageReleaseDefaults;
			return false;
		}
	}
}
