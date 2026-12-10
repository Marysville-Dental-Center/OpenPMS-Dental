// The gallery of SREL-2 (docs/specs/scheduling-releases.md, sections 2 and 5): the provider's window with its Online Scheduling tab, as FitGallery draws
// it. FitGallery runs no Load and has no database, so the state is made here, only when OPMS_UI_SREL2_GALLERY_STATE is set: "general" the tab added,
// the General tab shown; "defaults" two rule sets covering the provider (clinics on), both holding the one set (SREL-3); "differ" the rule sets
// holding different defaults, as read; "edited" a set typed, not saved yet; "notsaved" after a Save one rule set refused; "noclinics" one rule set
// without clinics; "notserved" the API's reason in the set's place; "new" a new provider's note; "noapi" the window as it is without an API address
// (no tab). Fictional rule sets, operatories and clinics only. Nothing is shown; no database.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.Reflection;
using System.Windows.Forms;
using CodeBase;
using OpenPmsDental;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.Scheduling;

namespace UiRefreshTests {
	///<summary>The gallery's preparation of the provider's window's Online Scheduling tab (FitGallery, after its sample content).</summary>
	public static class ReleaseDefaultsGallery {
		public const string VARIABLE_STATE="OPMS_UI_SREL2_GALLERY_STATE";
		public const string WINDOW_PROV_EDIT="OpenPmsDental.FormProvEdit";
		private const BindingFlags FLAGS=BindingFlags.Instance|BindingFlags.NonPublic|BindingFlags.Public;

		public static void Prepare(Control root,string window) {
			string state=Environment.GetEnvironmentVariable(VARIABLE_STATE)??"";
			if(window!=WINDOW_PROV_EDIT || state=="" || state=="noapi") {
				return;
			}
			Form? form=root as Form ?? root.FindForm();
			if(form==null) {
				return;
			}
			Call(form,"ReleaseDefaults_MakeTab");
			UserControlReleaseDefaults userControl=(UserControlReleaseDefaults)Get(form,"_userControlReleaseDefaults");
			userControl.Font=form.Font;
			bool hasClinics=state!="noclinics";
			List<ApiSettingChoice> listClinics=hasClinics ? new List<ApiSettingChoice> { new ApiSettingChoice(1,"North"),new ApiSettingChoice(2,"South") }
				: new List<ApiSettingChoice>();
			List<Operatory> listOperatories=new List<Operatory> {
				new Operatory { OperatoryNum=1,Abbrev="OP1",ClinicNum=hasClinics ? 1 : 0 },new Operatory { OperatoryNum=2,Abbrev="OP2",ClinicNum=hasClinics ? 1 : 0 },
				new Operatory { OperatoryNum=3,Abbrev="HYG1",ClinicNum=hasClinics ? 1 : 0 },new Operatory { OperatoryNum=4,Abbrev="OP3",ClinicNum=hasClinics ? 2 : 0 } };
			userControl.Init(state=="new" ? 0 : 3,hasClinics,new List<long>(),listClinics,listOperatories);
			if(state=="notserved") {
				userControl.Fill(SchedulingPresetsRead.NotServed("The OpenPMS API at pms.example.com:8443 does not offer the online scheduling rule sets this "
					+"version of Open PMS edits."));
			}
			else if(state!="general" && state!="new") {
				SchedulingPresetsRead schedulingPresetsRead=MakeRead(hasClinics,isSame:state=="defaults");
				SchedulingPresetDraft schedulingPresetDraftTyped=new SchedulingPresetDraft { OperatoryNums=new List<long> { 1,4 },
					WindowsText="Mo-Th 08:00-12:00\r\nFr 08:00-11:00",LatestDaysText="30" };
				if(state=="notsaved") {
					//After Save: Main office took the set (the operatories it offers); the rule set for all clinics refused it.
					SchedulingPresetRow schedulingPresetRowMain=schedulingPresetsRead.Rows[1];
					schedulingPresetRowMain.Rule.Releases!.Presets=new List<SchedulingReleasePreset> { SchedulingReleaseRulesLogic.ToPreset(
						new SchedulingPresetDraft { OperatoryNums=new List<long> { 1 },WindowsText=schedulingPresetDraftTyped.WindowsText,LatestDaysText="30" },3)! };
					schedulingPresetsRead.Rows[1]=SchedulingReleaseRulesLogic.ToRow(schedulingPresetRowMain.Rule,schedulingPresetRowMain.ETag,3);
					schedulingPresetsRead.Rows[0].Problem="Not authorized for Patient Services Setup.";
				}
				userControl.Fill(schedulingPresetsRead);
				if(state=="edited" || state=="notsaved") {
					userControl.SetDefaults(schedulingPresetDraftTyped);
				}
			}
			OpenPmsDental.UI.TabControl tabControl=(OpenPmsDental.UI.TabControl)Get(form,"tabControlProvider");
			if(state!="general") {
				tabControl.SelectedTab=(OpenPmsDental.UI.TabPage)Get(form,"_tabPageReleaseDefaults");
			}
			//Made after FitGallery's 150% font pass: the tab's texts at the scale, as LayoutManager gives them on a 150% screen (as SchedulingReleaseGallery).
			string textScale=Environment.GetEnvironmentVariable(FitGallery.VARIABLE_SCALE)??"";
			if(textScale.Trim()!="") {
				float scale=float.Parse(textScale.Trim(),CultureInfo.InvariantCulture);
				DesignSheetWindows.CreateHandles(tabControl);
				Font fontBody=new Font(UiTheme.FontBody.FontFamily,UiTheme.FontBody.Size*scale,UiTheme.FontBody.Style);
				((Control)Get(userControl,"comboOps")).Font=fontBody;
				GridStyleGallery.ScaleFontsAsWindowsDoes(userControl,scale);
			}
		}

		///<summary>The rule sets covering the provider (fictional): with clinics one for North and one for all clinics (off); without, one. isSame: the
		///rule set for all clinics holds the provider's defaults too.</summary>
		private static SchedulingPresetsRead MakeRead(bool hasClinics,bool isSame) {
			SchedulingPresetsRead schedulingPresetsRead=new SchedulingPresetsRead();
			SchedulingRule schedulingRuleMain=new SchedulingRule { RuleNum=301,Name="Main office",IsEnabled=true,ClinicNum=hasClinics ? 1 : (long?)null,
				OperatoryNums=new List<long> { 1,2,3 },Releases=new SchedulingReleaseRules { Enabled=true,DefaultLatestDays=45,
				Presets=new List<SchedulingReleasePreset> { new SchedulingReleasePreset { ProvNum=3,OperatoryNums=new List<long> { 1 },
					Windows=new List<SchedulingReleaseWindowPattern> { new SchedulingReleaseWindowPattern { Days=new List<string> { "Tuesday","Thursday" },
						Start="13:00",End="17:00" } } } } } };
			if(!hasClinics) {
				schedulingPresetsRead.Rows.Add(SchedulingReleaseRulesLogic.ToRow(schedulingRuleMain,"\"sr301-1\"",3));
				return schedulingPresetsRead;
			}
			SchedulingRule schedulingRuleAll=new SchedulingRule { RuleNum=302,Name="Evenings, all clinics",IsEnabled=false,ClinicNum=null,
				Releases=new SchedulingReleaseRules { Enabled=false,DefaultLatestDays=60 } };
			if(isSame) {
				schedulingRuleAll.Releases.Presets=new List<SchedulingReleasePreset> { new SchedulingReleasePreset { ProvNum=3,OperatoryNums=new List<long> { 1 },
					Windows=new List<SchedulingReleaseWindowPattern> { new SchedulingReleaseWindowPattern { Days=new List<string> { "Tuesday","Thursday" },
						Start="13:00",End="17:00" } } } };
			}
			schedulingPresetsRead.Rows.Add(SchedulingReleaseRulesLogic.ToRow(schedulingRuleAll,"\"sr302-1\"",3));
			schedulingPresetsRead.Rows.Add(SchedulingReleaseRulesLogic.ToRow(schedulingRuleMain,"\"sr301-1\"",3));
			return schedulingPresetsRead;
		}

		private static object Get(object target,string name) {
			FieldInfo fieldInfo=target.GetType().GetField(name,FLAGS) ?? throw new MissingFieldException(target.GetType().Name,name);
			return fieldInfo.GetValue(target) ?? throw new InvalidOperationException(name+" is null.");
		}

		private static void Call(object target,string name,params object[] arrayArgs) {
			MethodInfo methodInfo=target.GetType().GetMethod(name,FLAGS) ?? throw new MissingMethodException(target.GetType().Name,name);
			methodInfo.Invoke(target,arrayArgs);
		}
	}
}
