// What the actions of the security area stand on: users and groups of their own, never the five users of the start, and the windows they are changed in.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Forms;
using CodeBase;
using OpenPmsDental;
using OpenPmsDental.UI;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.SecurityArea;
using UnitTestsCore;
using static ApiTrialTests.WindowParts;

namespace ApiTrialTests.Actions {
	internal static class SecurityRows {
		///<summary>Of the users made here. Never said, not even when it is wrong.</summary>
		internal const string PASSWORD="Made-up-1";
		internal const string PASSWORD_NEW="Made-up-Word-2";

		///<summary>The same name on both sides, and another one in the next action: what an action leaves stays until the next reset.</summary>
		internal static string NewName(string start) {
			return start+(PIn.Long(DataCore.GetScalar("SELECT COUNT(*) FROM userod"))+PIn.Long(DataCore.GetScalar("SELECT COUNT(*) FROM usergroup"))
				+PIn.Long(DataCore.GetScalar("SELECT COUNT(*) FROM provider"))+PIn.Long(DataCore.GetScalar("SELECT COUNT(*) FROM clinic")));
		}

		internal static long NewGroup(string name,params EnumPermType[] arrayPermTypes) {
			return NewGroupNamed(NewName(name),arrayPermTypes);
		}

		///<summary>For two at once: the direct side arranges twice and the other side once, so that a name that counts would be another one.</summary>
		internal static long NewGroupNamed(string name,params EnumPermType[] arrayPermTypes) {
			long userGroupNum=UserGroups.Insert(new UserGroup { Description=name });
			foreach(EnumPermType permType in arrayPermTypes) {
				GroupPermissions.Insert(new GroupPermission { UserGroupNum=userGroupNum,PermType=permType });
			}
			RefreshCaches();
			return userGroupNum;
		}

		///<summary>With the salt written here, so that both sides have the same row.</summary>
		internal static PasswordContainer GetContainer(string password) {
			const string SALT="made-up-salt";
			return new PasswordContainer(HashTypes.SHA3_512,SALT,Authentication.GetHash(password,SALT,HashTypes.SHA3_512));
		}

		///<summary>Made as if nobody were signed in: what a user may give a new one is not what this is for.</summary>
		internal static long NewUser(long userGroupNum,Action<Userod>? actionFill=null) {
			Userod userod=new Userod { UserName=NewName("kim.example"),PasswordIsStrong=true };
			userod.SetPassword(GetContainer(PASSWORD));
			actionFill?.Invoke(userod);
			Userod userodSignedIn=Security.CurUser;
			Security.CurUser=null;
			try {
				Userods.Insert(userod,new List<long> { userGroupNum });
			}
			finally {
				Security.CurUser=userodSignedIn;
			}
			RefreshCaches();
			return userod.UserNum;
		}

		///<summary>For two at once, as NewGroupNamed: with no look at the names there are.</summary>
		internal static long NewUserNamed(string name,long userGroupNum) {
			Userod userod=new Userod { UserName=name,PasswordIsStrong=true };
			userod.SetPassword(GetContainer(PASSWORD));
			OpenPmsDentalBusiness.Crud.UserodCrud.Insert(userod);
			UserGroupAttaches.SyncForUser(userod,new List<long> { userGroupNum });
			RefreshCaches();
			return userod.UserNum;
		}

		internal static void RefreshCaches() {
			Cache.Refresh(InvalidType.Security,InvalidType.UserClinics,InvalidType.Providers);
		}

		///<summary>A user in a group of their own, and a second group.</summary>
		internal static void ArrangeUser(TrialContext x) {
			x.Keys["group"]=NewGroup("Example group ",EnumPermType.AppointmentsModule);
			x.Keys["second"]=NewGroup("Other group ",EnumPermType.ChartModule);
			x.Keys["user"]=NewUser(x.Keys["group"]);
		}

		///<summary>An administrator or anybody else of the action's own signs in, until the harness signs in the next action's user.</summary>
		internal static void SignInAs(long userNum) {
			Security.CurUser=Userods.GetUserNoCache(userNum);
			if(SecurityCalls.IsOn()) {
				ApiConnection.EndSession();
				ApiConnection.NoteSignIn(Security.CurUser,ApiAuthMethod.Password);
			}
		}

		///<summary>Setup > Security, with the window it opens by itself: Edit User from its list.</summary>
		internal static void EditUser(TrialContext x,Action<Form> action,long userNum=0) {
			x.Windows[nameof(FormUserEdit)]=action;
			using FormUserEdit formUserEdit=new FormUserEdit(Userods.GetUserNoCache(userNum==0 ? x.Keys["user"] : userNum));
			x.Say("Edit User",formUserEdit.ShowDialog());
		}

		internal static void InSecurity(TrialContext x,Action<Form> action) {
			x.Windows[nameof(FormSecurity)]=action;
			using FormSecurity formSecurity=new FormSecurity();
			formSecurity.ShowDialog();
			SecurityLogs.MakeLogEntry(EnumPermType.SecurityAdmin,0,"Security Window");//as the menu
		}

		internal static void InProviders(TrialContext x,Action<Form> action) {
			x.Windows[nameof(FormProviderSetup)]=action;
			using FormProviderSetup formProviderSetup=new FormProviderSetup();
			formProviderSetup.ShowDialog();
			SecurityLogs.MakeLogEntry(EnumPermType.ProviderEdit,0,"Provider Setup",0,SecurityLogs.LogSource,DateTime.MinValue);//as the menu
		}

		internal static void SelectProvider(Form form,long provNum) {
			Select(form,"gridMain",Find<Provider>(form,"gridMain",y => y.ProvNum==provNum));
		}

		internal static void EditProvider(TrialContext x,Action<Form> action,long provNum=0) {
			InProviders(x,form => {
				x.Windows[nameof(FormProvEdit)]=action;
				int index=Find<Provider>(form,"gridMain",y => y.ProvNum==(provNum==0 ? x.Keys["provider"] : provNum));
				if(index<0) {//hidden
					Get<OpenPmsDental.UI.CheckBox>(form,"checkShowHidden").Checked=true;
					Press(form,"checkShowHidden_Click");
					index=Find<Provider>(form,"gridMain",y => y.ProvNum==(provNum==0 ? x.Keys["provider"] : provNum));
				}
				if(index<0) {
					x.Say("In the list",false);
					return;
				}
				Press(form,"gridMain_CellDoubleClick",form,Click(index));
			});
		}

		internal static void InClinics(TrialContext x,Action<Form> action) {
			x.Windows[nameof(FormClinics)]=action;
			using FormClinics formClinics=new FormClinics { DoIncludeHQInList=true,IsMultiSelect=true };
			formClinics.ShowDialog();
			if(!SecurityCalls.IsOn()) {//as the menu
				SecurityLogs.MakeLogEntry(EnumPermType.ClinicEdit,0,"Clinics");
			}
		}

		internal static void EditClinic(TrialContext x,Action<Form> action,long clinicNum=0) {
			InClinics(x,form => {
				x.Windows[nameof(FormClinicEdit)]=action;
				Get<OpenPmsDental.UI.CheckBox>(form,"checkShowHidden").Checked=true;
				int index=Find<Clinic>(form,"gridMain",y => y.ClinicNum==(clinicNum==0 ? x.Keys["clinic"] : clinicNum));
				if(index<0) {
					x.Say("In the list",false);
					return;
				}
				Press(form,"gridMain_CellDoubleClick",form,Click(index));
			});
		}

		internal static void ArrangeProvider(TrialContext x) {
			x.Keys["provider"]=ProviderT.CreateProvider(NewName("TP"),"Pat","Example",FeeScheds.GetFirst(true).FeeSchedNum);
			RefreshCaches();
		}

		///<summary>Up and Down number all providers in the order of the list, and the database lists those with the same number as it likes: so none have the same one before.</summary>
		internal static void ArrangeProvidersInOrder(TrialContext x) {
			ArrangeProvider(x);
			Number("provider","ProvNum",0);
			RefreshCaches();
		}

		///<summary>Clinics puts wrong numbers right when it closes, whatever was done in it: only an action that is about that has them wrong.</summary>
		internal static void NumberClinics() {
			Number("clinic","ClinicNum",1);
			Cache.Refresh(InvalidType.Providers);
		}

		///<summary>By name before the key: a row that an action added has another key on each side, and would have another place among those with the same number.</summary>
		private static void Number(string table,string key,int first) {
			List<long> listKeys=DataCore.GetTable("SELECT "+key+" FROM "+table+" ORDER BY ItemOrder,Abbr,"+key).Select().Select(x => PIn.Long(x[key].ToString())).ToList();
			for(int i=0;i<listKeys.Count;i++) {
				DataCore.NonQ("UPDATE "+table+" SET ItemOrder="+POut.Int(first+i)+" WHERE "+key+"="+POut.Long(listKeys[i]));
			}
		}

		///<summary>The clinic of the user who is restricted to one, without values of its own: another clinic does not exist for that user, and the right would not be asked.</summary>
		internal static void ArrangeClinicOfTheRestricted(TrialContext x) {
			x.Keys["clinic"]=Rows.CLINIC;
			DataCore.NonQ("DELETE FROM clinicpref WHERE ClinicNum="+POut.Long(Rows.CLINIC));
			Cache.Refresh(InvalidType.ClinicPrefs);
		}

		internal static void ArrangeClinic(TrialContext x) {
			NumberClinics();
			string name=NewName("Example ");
			x.Keys["clinic"]=Clinics.Insert(new Clinic { Description=name+" Clinic",Abbr=name,Phone="5035550170",Address="7 Third Street",City="Salem",State="OR",Zip="97301",
				ItemOrder=Clinics.GetClinicsNoCache().Max(y => y.ItemOrder)+1 });
			Cache.Refresh(InvalidType.Providers,InvalidType.ClinicPrefs);
		}

		internal static ODGridClickEventArgs Click(int row,int col=0) {
			return new ODGridClickEventArgs(col,row,MouseButtons.Left);
		}

		internal static int Find<T>(Form form,string grid,Predicate<T> match) {
			return Get<GridOD>(form,grid).ListGridRows.FindIndex(y => y.Tag is T tag && match(tag));
		}

		internal static void Select(Form form,string grid,int index) {
			GridOD gridOD=Get<GridOD>(form,grid);
			gridOD.SetAll(false);
			gridOD.SetSelected(index,true);
		}

		///<summary>A click on the check box of a permission, as the tree finds it by the place of the pointer.</summary>
		internal static void Tick(UserControlSecurityTree userControlSecurityTree,EnumPermType enumPermType) {
			TreeView treeView=Get<TreeView>(userControlSecurityTree,"treePermissions");
			IEnumerable<TreeNode> All(TreeNodeCollection treeNodeCollection) {
				return treeNodeCollection.Cast<TreeNode>().SelectMany(x => new[] { x }.Concat(All(x.Nodes)));
			}
			TreeNode treeNode=All(treeView.Nodes).First(x => x.Tag is EnumPermType permType && permType==enumPermType);
			treeNode.EnsureVisible();
			int left=treeNode.Level==0 ? 30 : treeNode.Level==1 ? 48 : 67;
			Press(userControlSecurityTree,"treePermissions_MouseDown",treeView,new MouseEventArgs(MouseButtons.Left,1,left,treeNode.Bounds.Top+treeNode.Bounds.Height/2,0));
		}
	}
}
