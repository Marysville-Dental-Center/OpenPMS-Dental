// BUGS-ACCESS: runs a window's code on its own STA thread and answers what it shows: a message box with the button the test names, another window
// with the test's own action. Nothing waits for a person. The texts of the message boxes are returned.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Data;
using System.Globalization;
using System.Linq;
using System.Reflection;
using System.Runtime.ExceptionServices;
using System.Threading;
using System.Windows.Forms;
using CodeBase;
using DataConnectionBase;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDental;
using OpenPmsDentalBusiness;

namespace ODOPTSTests {
	internal static class AccessRig {
		private const BindingFlags FLAGS=BindingFlags.Instance|BindingFlags.NonPublic|BindingFlags.Public;

		///<summary>arrayAnswers: the button pressed is the first of these the box has. actionWindow gets each other window that opens over the first one,
		///once; a window still open after it is closed.</summary>
		internal static List<string> Run(Action action,DialogResult[]? arrayAnswers=null,Action<Form>? actionWindow=null) {
			arrayAnswers=arrayAnswers??new[] { DialogResult.OK,DialogResult.Yes };
			ExceptionDispatchInfo? exceptionDispatchInfo=null;
			List<string> listMessages=new List<string>();
			HashSet<Form> hashSetForms=new HashSet<Form>();
			bool isAnswering=false;
			void Keep(Action actionKept) {
				try {
					actionKept();
				}
				catch(Exception ex) {
					exceptionDispatchInfo=ExceptionDispatchInfo.Capture(ex is TargetInvocationException && ex.InnerException!=null ? ex.InnerException : ex);
				}
			}
			Thread thread=new Thread(() => {
				ScratchDb.SetCulture();
				using System.Windows.Forms.Timer timer=new System.Windows.Forms.Timer { Interval=20 };
				timer.Tick+=(sender,e) => {
					List<Form> listForms=Application.OpenForms.Cast<Form>().Where(x => x.Modal && x.Visible && !x.IsDisposed).ToList();
					FormUiMessageBox? formUiMessageBox=listForms.OfType<FormUiMessageBox>().LastOrDefault();
					if(formUiMessageBox!=null) {
						if(hashSetForms.Add(formUiMessageBox)) {
							listMessages.Add(formUiMessageBox.ControlText.Text);
						}
						DialogResult[] arrayResults=Get<DialogResult[]>(formUiMessageBox,"_arrayResults");//of its buttons
						Call(formUiMessageBox,"Answer",arrayAnswers.Where(x => arrayResults.Contains(x)).DefaultIfEmpty(arrayResults[0]).First());//as a click on the button
						return;
					}
					if(isAnswering) {
						return;//the action of the window below has not come back yet
					}
					Form? form=listForms.LastOrDefault();
					if(form==null) {
						return;
					}
					if(hashSetForms.Add(form) && actionWindow!=null) {
						isAnswering=true;
						Keep(() => actionWindow(form));
						isAnswering=false;
						return;
					}
					form.Close();
				};
				timer.Start();
				Keep(action);
			});
			thread.SetApartmentState(ApartmentState.STA);
			thread.IsBackground=true;
			thread.Start();
			Assert.IsTrue(thread.Join(TimeSpan.FromMinutes(2)),"The window did not come back.");
			exceptionDispatchInfo?.Throw();
			return listMessages;
		}

		internal static void Call(object window,string method,params object?[] arrayArgs) {
			MethodInfo? methodInfo=window.GetType().GetMethod(method,FLAGS);
			Assert.IsNotNull(methodInfo,"No method "+method);
			if(arrayArgs.Length==0) {
				arrayArgs=new object?[methodInfo!.GetParameters().Length];
			}
			methodInfo!.Invoke(window,arrayArgs);
		}

		internal static T Get<T>(object window,string field) {
			FieldInfo? fieldInfo=window.GetType().GetField(field,FLAGS);
			Assert.IsNotNull(fieldInfo,"No field "+field);
			return (T)fieldInfo!.GetValue(window)!;
		}

		///<summary>One stored value of a row.</summary>
		internal static string Value(string table,string column,string key,long num) {
			return DataCore.GetScalar("SELECT "+column+" FROM "+table+" WHERE "+key+"="+POut.Long(num));
		}

		internal static string UserValue(string column,long userNum) {
			return Value("userod",column,"UserNum",userNum);
		}

		///<summary>The largest number of a table, to look only at the rows made after it.</summary>
		internal static long MaxNum(string table,string key) {
			return PIn.Long(DataCore.GetScalar("SELECT COALESCE(MAX("+key+"),0) FROM "+table));
		}

		///<summary>The texts logged under Security Admin, or another permission, after an entry.</summary>
		internal static List<string> LogTexts(long securityLogNumAfter,EnumPermType permType=EnumPermType.SecurityAdmin) {
			DataTable table=DataCore.GetTable("SELECT LogText FROM securitylog WHERE SecurityLogNum>"+POut.Long(securityLogNumAfter)
				+" AND PermType="+POut.Int((int)permType)+" ORDER BY SecurityLogNum");
			return table.Select().Select(x => x["LogText"].ToString()!).ToList();
		}

		///<summary>How many times the action told the other computers that preferences, or another type, changed (DataValid, which the main window sends on).</summary>
		internal static int CountPrefSignals(Action action,InvalidType invalidType=InvalidType.Prefs) {
			int count=0;
			void Invalid(object? sender,ValidEventArgs e) {
				if(e.ITypes.Contains(invalidType)) {
					count++;
				}
			}
			DataValid.EventInvalid+=Invalid;
			try {
				action();
			}
			finally {
				DataValid.EventInvalid-=Invalid;
			}
			return count;
		}

		internal static string NewName(string start) {
			return start+Guid.NewGuid().ToString("N").Substring(0,10);
		}

		///<summary>A user with a password, in a group of their own without a permission, or in the groups given.</summary>
		internal static Userod NewUser(string password="Synthetic-1",Action<Userod>? actionFill=null,params long[] arrayUserGroupNums) {
			if(arrayUserGroupNums.Length==0) {
				arrayUserGroupNums=new[] { NewGroup() };
			}
			Userod userod=new Userod { UserName=NewName("user ") };
			if(password!="") {
				userod.SetPassword(Authentication.GenerateLoginDetailsSHA512(password));
			}
			actionFill?.Invoke(userod);
			//Made as if nobody were signed in: what a signed-in user may give a new one (UserRules) is not what this is for.
			Userod? userodSignedIn=Security.CurUser;
			Security.CurUser=null;
			try {
				userod.UserNum=Userods.Insert(userod,arrayUserGroupNums.ToList());
			}
			finally {
				Security.CurUser=userodSignedIn;
			}
			Userods.RefreshCache();
			UserGroupAttaches.RefreshCache();
			return userod;
		}

		internal static long NewGroup(params EnumPermType[] arrayPermTypes) {
			long userGroupNum=UserGroups.Insert(new UserGroup { Description=NewName("group ") });
			foreach(EnumPermType permType in arrayPermTypes) {
				GroupPermissions.Insert(new GroupPermission { UserGroupNum=userGroupNum,PermType=permType });
			}
			UserGroups.RefreshCache();
			GroupPermissions.RefreshCache();
			return userGroupNum;
		}

		///<summary>With the eClinicalWorks link on or off in this mode (0 tight, 1 stand-alone, 2 full), and as it was afterwards.</summary>
		internal static void WithEcw(bool isOn,string mode,Action action) {
			Program program=Programs.GetCur(ProgramName.eClinicalWorks);
			string modeOld=ProgramProperties.GetPropVal(program.ProgramNum,"eClinicalWorksMode");
			void Set(bool isOnNow,string modeNow) {
				DataCore.NonQ("UPDATE program SET Enabled="+POut.Bool(isOnNow)+" WHERE ProgramNum="+POut.Long(program.ProgramNum));
				DataCore.NonQ("UPDATE programproperty SET PropertyValue='"+POut.String(modeNow)+"' WHERE ProgramNum="+POut.Long(program.ProgramNum)+" AND PropertyDesc='eClinicalWorksMode'");
				Programs.RefreshCache();
				ProgramProperties.RefreshCache();
			}
			bool isOnOld=program.Enabled;
			Set(isOn,mode);
			try {
				action();
			}
			finally {
				Set(isOnOld,modeOld);
			}
		}
	}

	///<summary>Preferences as a test needs them, put back afterwards.</summary>
	internal sealed class PrefsFor:IDisposable {
		private readonly Dictionary<string,string> _dictOld=new Dictionary<string,string>();

		internal PrefsFor(params (PrefName prefName,string value)[] arrayPrefs) {
			foreach((PrefName prefName,string value) in arrayPrefs) {
				_dictOld[prefName.ToString()]=ScratchDb.GetPrefRaw(prefName.ToString())??"";
				ScratchDb.SetPrefRaw(prefName.ToString(),value);
			}
		}

		public void Dispose() {
			foreach(KeyValuePair<string,string> pair in _dictOld) {
				ScratchDb.SetPrefRaw(pair.Key,pair.Value);
			}
		}
	}
}
