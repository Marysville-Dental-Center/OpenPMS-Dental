// The security area, second half (docs/specs/api-security-practice.md; port note MA-ROUTE-SECURITY): providers, clinics and their preferences, SSH host keys, replication servers, old entries of the
// Audit Trail and the maintenance checks.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Reflection;
using System.Windows.Forms;
using CodeBase;
using OpenPmsDental;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api.SecurityArea;
using UnitTestsCore;
using static ApiTrialTests.Actions.SecurityRows;
using static ApiTrialTests.WindowParts;

namespace ApiTrialTests.Actions {
	public static class SecuritySetupActions {
		private const string FINGERPRINT="SHA256:AAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAA";
		private const string FINGERPRINT_OTHER="SHA256:BBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBA";
		private const string HOST="files.example.com";

		private static readonly TrialAction[] _arrayProviders=new[] {
			#region Providers
			new TrialAction("A provider is added at the end of the list",x => { },x => AddProvider(x,0)) { Permission=EnumPermType.ProviderAdd },
			new TrialAction("A provider is added before another one",ArrangeProvider,x => AddProvider(x,x.Keys["provider"])) { Permission=EnumPermType.ProviderAdd },
			new TrialAction("A provider's name and numbers are changed",ArrangeProvider,x => EditProvider(x,form => {
				Type(form,"textSuffix","DDS");
				Type(form,"textNationalProvID","1000000004");
				Type(form,"textStateLicense","L-100");
				Type(form,"textDEANum","AB1234563");
				Press(form,"butSave_Click");
			})),
			new TrialAction("A provider's box is emptied",x => {
				ArrangeProvider(x);
				DataCore.NonQ("UPDATE provider SET Suffix='DDS',MI='A' WHERE ProvNum="+POut.Long(x.Keys["provider"]));
				RefreshCaches();
			},x => EditProvider(x,form => {
				Type(form,"textSuffix","");
				Type(form,"textMI","");
				Press(form,"butSave_Click");
			})),
			new TrialAction("A provider works in one clinic only",ArrangeProvider,x => EditProvider(x,form => {
				Get<OpenPmsDental.UI.CheckBox>(form,"checkAllClinics").Checked=false;
				OpenPmsDental.UI.ListBox listBox=Get<OpenPmsDental.UI.ListBox>(form,"listBoxClinics");
				listBox.SetSelected(listBox.Items.GetAll<Clinic>().FindIndex(y => y.ClinicNum==Rows.CLINIC));
				Press(form,"butSave_Click");
			})),
			new TrialAction("A provider works in all clinics again",x => {
				ArrangeProvider(x);
				DataCore.NonQ("INSERT INTO providercliniclink (ProvNum,ClinicNum) VALUES ("+POut.Long(x.Keys["provider"])+","+POut.Long(Rows.CLINIC)+")");
				Cache.Refresh(InvalidType.ProviderClinicLink);
			},x => EditProvider(x,form => {
				Get<OpenPmsDental.UI.CheckBox>(form,"checkAllClinics").Checked=true;
				Press(form,"butSave_Click");
			})),
			new TrialAction("A provider gets a supplemental ID",ArrangeProvider,x => EditProvider(x,form => {
				x.Windows[nameof(FrmProviderIdentEdit)]=formIdent => {
					Type(formIdent,"textPayorID","EX001");
					Type(formIdent,"textIDNumber","77-1");
					Press(formIdent,"butSave_Click");
				};
				Press(form,"butAdd_Click");
				Press(form,"butSave_Click");
			})),
			new TrialAction("A provider's supplemental ID is deleted",x => {
				ArrangeProvider(x);
				ProviderIdents.Insert(new ProviderIdent { ProvNum=x.Keys["provider"],PayorID="EX001",IDNumber="77-1" });
				ProviderIdents.RefreshCache();
			},x => EditProvider(x,form => {
				Get<OpenPmsDental.UI.GridOD>(form,"gridProvIdent").SetSelected(0,true);
				Press(form,"butDelete_Click");
				Press(form,"butSave_Click");
			})),
			new TrialAction("A provider with a schedule is hidden",x => {
				ArrangeProvider(x);
				DataCore.NonQ("INSERT INTO schedule (SchedDate,StartTime,StopTime,SchedType,ProvNum,Note) VALUES (CURDATE()+INTERVAL 40 DAY,'09:00:00','12:00:00',1,"+POut.Long(x.Keys["provider"])+",'')");
			},x => EditProvider(x,form => {
				Get<OpenPmsDental.UI.CheckBox>(form,"checkIsHidden").Checked=true;
				Press(form,"butSave_Click");
			})),
			new TrialAction("A provider is changed while somebody else changes another field",ArrangeProvider,ChangeProviderAsRead) { Read=ReadProvider,
				Between=x => DataCore.NonQ("UPDATE provider SET NationalProvID='1000000012' WHERE ProvNum="+POut.Long(x.Keys["provider"])) },
			new TrialAction("A provider is changed while somebody else moves them in the list",ArrangeProvidersInOrder,ChangeProviderAsRead) { Read=ReadProvider,
				Between=x => DataCore.NonQ("UPDATE provider SET ItemOrder="+DataCore.GetTable("SELECT MAX(ItemOrder)+1 FROM provider").Rows[0][0]+" WHERE ProvNum="+POut.Long(x.Keys["provider"])) },
			new TrialAction("A provider is changed while somebody else adds one before them",ArrangeProvidersInOrder,ChangeProviderAsRead) { Read=ReadProvider,
				Between=x => {
					int itemOrder=((Provider)x.Kept["provider"]).ItemOrder;
					DataCore.NonQ("UPDATE provider SET ItemOrder=ItemOrder+1 WHERE ItemOrder>="+POut.Int(itemOrder));
					long provNum=ProviderT.CreateProvider(NewName("NP"),"Nia","Example",FeeScheds.GetFirst(true).FeeSchedNum);
					DataCore.NonQ("UPDATE provider SET ItemOrder="+POut.Int(itemOrder)+" WHERE ProvNum="+POut.Long(provNum));
				} },
			new TrialAction("A provider moves up",ArrangeProvidersInOrder,x => InProviders(x,form => {
				SelectProvider(form,x.Keys["provider"]);
				Press(form,"butUp_Click");
			})),
			new TrialAction("The providers are alphabetized",ArrangeProvider,x => InProviders(x,form => Press(form,"butAlphabetize_Click"))) { Permission=EnumPermType.ProviderAlphabetize },
			new TrialAction("A user is made for a provider",x => {
				ArrangeProvider(x);
				x.Keys["group"]=NewGroup("Provider group ",EnumPermType.ChartModule);
			},x => InProviders(x,form => {
				SelectProvider(form,x.Keys["provider"]);
				Get<OpenPmsDental.UI.ComboBox>(form,"comboUserGroup").SetSelectedKey<UserGroup>(x.Keys["group"],y => y.UserGroupNum);
				Press(form,"butCreateUsers_Click");
			})) { Permission=EnumPermType.SecurityAdmin },
			new TrialAction("A student is added",ArrangeSchool,x => InStudents(x,form => {
				x.Windows[nameof(FormProvStudentEdit)]=formStudent => {
					Type(formStudent,"textFirstName","Ann");
					Type(formStudent,"textLastName","Example");
					Type(formStudent,"textAbbr",NewName("A"));
					Type(formStudent,"textUserName",NewName("ann"));
					Press(formStudent,"butSave_Click");
				};
				Press(form,"butAdd_Click");
			})) { Permission=EnumPermType.AdminDentalStudents },
			new TrialAction("A student gets another user name and password",x => {
				ArrangeSchool(x);
				ArrangeProvider(x);
				DataCore.NonQ("UPDATE provider SET SchoolClassNum="+POut.Long(x.Keys["class"])+" WHERE ProvNum="+POut.Long(x.Keys["provider"]));
				NewUser(PrefC.GetLong(PrefName.SecurityGroupForStudents),y => y.ProvNum=x.Keys["provider"]);
			},x => InStudents(x,form => {
				x.Windows[nameof(FormProvStudentEdit)]=formStudent => {
					Type(formStudent,"textUserName",NewName("sam"));
					Type(formStudent,"textPassword",PASSWORD_NEW);
					Press(formStudent,"butSave_Click");
				};
				Press(form,"gridMain_CellDoubleClick",form,Click(Find<Provider>(form,"gridMain",y => y.ProvNum==x.Keys["provider"])));
			})) { Permission=EnumPermType.AdminDentalStudents },
			new TrialAction("The colours of two students are changed",x => {
				ArrangeSchool(x);
				foreach(string key in new[] { "provider","second" }) {
					x.Keys[key]=ProviderT.CreateProvider(NewName("ST"),"Sam","Student",FeeScheds.GetFirst(true).FeeSchedNum);
					DataCore.NonQ("UPDATE provider SET SchoolClassNum="+POut.Long(x.Keys["class"])+" WHERE ProvNum="+POut.Long(x.Keys[key]));
				}
				RefreshCaches();
			},x => {
				x.Windows[nameof(FormProvStudentBulkEdit)]=form => {
					OpenPmsDental.UI.GridOD gridOD=Get<OpenPmsDental.UI.GridOD>(form,"gridStudents");
					string[] arrayProvNums=new[] { x.Keys["provider"].ToString(),x.Keys["second"].ToString() };
					gridOD.SetSelected(Enumerable.Range(0,gridOD.ListGridRows.Count).Where(y => arrayProvNums.Contains(gridOD.ListGridRows[y].Cells[0].Text)).ToArray(),true);
					Get<Control>(form,"butColor").BackColor=Color.FromArgb(255,10,120,200);
					Get<Control>(form,"butOutlineColor").BackColor=Color.FromArgb(255,20,40,60);
					Press(form,"butBulkEdit_Click");
				};
				using FormProvStudentBulkEdit formProvStudentBulkEdit=new FormProvStudentBulkEdit();
				formProvStudentBulkEdit.ShowDialog();
			}) { Permission=EnumPermType.AdminDentalStudents },
			new TrialAction("The suffix of an old provider is changed",x => { },x => EditProvider(x,form => {
				Type(form,"textSuffix","RDH");
				Press(form,"butSave_Click");
			},x.Keys["provider"])) { KindsOf="provider" },
			#endregion Providers
		};

		private static readonly TrialAction[] _arrayClinics=new[] {
			#region Clinics
			new TrialAction("A clinic is added",x => NumberClinics(),x => InClinics(x,form => {
				string name=NewName("New ");
				x.Windows[nameof(FormClinicEdit)]=formClinicEdit => {
					Type(formClinicEdit,"textDescription",name+" Clinic");
					Type(formClinicEdit,"textClinicAbbr",name);
					Type(formClinicEdit,"textPhone","(503)555-0171");
					Press(formClinicEdit,"butSave_Click");
				};
				Press(form,"butAdd_Click");
			})),
			new TrialAction("A clinic's address and phone are changed",x => {
				ArrangeClinic(x);
				DataCore.NonQ("UPDATE clinic SET ItemOrder=ItemOrder+1 WHERE ClinicNum="+POut.Long(x.Keys["clinic"]));//put right when Clinics closes
				Cache.Refresh(InvalidType.Providers);
			},x => EditClinic(x,form => {
				Type(form,"textAddress","9 Fourth Street");
				Type(form,"textPhone","(503)555-0172");
				Press(form,"butSave_Click");
			})),
			new TrialAction("A clinic gets a billing type of its own",ArrangeClinic,x => EditClinic(x,form => {
				Get<OpenPmsDental.UI.ComboBox>(form,"comboDefaultBillingType").SetSelectedDefNum(Defs.GetDefsForCategory(DefCat.BillingTypes,true).Last().DefNum);
				Get<OpenPmsDental.UI.CheckBox>(form,"checkAlwaysAssignBenToPatient").Checked=true;
				Press(form,"butSave_Click");
			})),
			new TrialAction("A clinic uses the practice's billing type again",x => {
				ArrangeClinic(x);
				ClinicPrefs.Insert(new ClinicPref { ClinicNum=x.Keys["clinic"],PrefName=PrefName.PracticeDefaultBillType,ValueString=POut.Long(Defs.GetDefsForCategory(DefCat.BillingTypes,true).Last().DefNum) });
				ClinicPrefs.RefreshCache();
			},x => EditClinic(x,form => {
				Get<OpenPmsDental.UI.ComboBox>(form,"comboDefaultBillingType").SetSelectedDefNum(0);
				Press(form,"butSave_Click");
			})),
			new TrialAction("A clinic gets a specialty",ArrangeSpecialty,x => EditClinic(x,form => {
				x.Windows[nameof(FormDefinitionPicker)]=formPicker => {
					Get<OpenPmsDental.UI.GridOD>(formPicker,"gridMain").SetSelected(Find<Def>(formPicker,"gridMain",y => y.DefNum==x.Keys["specialty"]),true);
					Press(formPicker,"butOK_Click");
				};
				Press(form,"butAdd_Click");
				Press(form,"butSave_Click");
			})),
			new TrialAction("A clinic is hidden",ArrangeClinic,x => EditClinic(x,form => {
				Get<OpenPmsDental.UI.CheckBox>(form,"checkHidden").Checked=true;
				Press(form,"butSave_Click");
			})),
			new TrialAction("A clinic moves up",ArrangeClinic,x => InClinics(x,form => {
				Select(form,"gridMain",Find<Clinic>(form,"gridMain",y => y.ClinicNum==x.Keys["clinic"]));
				Press(form,"butUp_Click");
			})),
			new TrialAction("A clinic's sheet for prescriptions is chosen",x => {
				ArrangeClinicOfTheRestricted(x);
				x.Keys["sheet"]=SheetDefs.InsertOrUpdate(new SheetDef(SheetTypeEnum.Rx) { Description=NewName("Rx "),SheetFieldDefs=new List<SheetFieldDef>(),IsNew=true });
				DataCore.NonQ("UPDATE sheetdef SET DateTCreated=CURDATE() WHERE SheetDefNum="+POut.Long(x.Keys["sheet"]));
				SheetDefs.RefreshCache();
			},x => {
				x.Windows[nameof(FormSheetDefDefaults)]=form => {
					Get<OpenPmsDental.UI.ComboBoxClinicPicker>(form,"comboClinicDefault").ClinicNumSelected=x.Keys["clinic"];
					Press(form,"comboClinicDefault_SelectionChangeCommitted");
					Get<OpenPmsDental.UI.ComboBox>(form,"comboRx").SetSelectedKey<SheetDef>(x.Keys["sheet"],y => y.SheetDefNum);
					Press(form,"butSave_Click");
				};
				using FormSheetDefDefaults formSheetDefDefaults=new FormSheetDefDefaults();
				x.Say("Sheet Defaults",formSheetDefDefaults.ShowDialog());
			}) { Permission=EnumPermType.Setup },
			new TrialAction("The fax of an old clinic is changed",x => NumberClinics(),x => EditClinic(x,form => {
				Type(form,"textFax","(503)555-0173");
				Press(form,"butSave_Click");
			},x.Keys["clinic"])) { KindsOf="clinic" },
			#endregion Clinics
		};

		private static readonly TrialAction[] _arrayServers=new[] {
			#region SSH host keys and replication
			new TrialAction("A server's new key is accepted",x => {
				ArrangeKey(x);
				DataCore.NonQ("UPDATE sshhostkey SET RefusedKeyType='ssh-ed25519',RefusedFingerprintSha256='"+FINGERPRINT_OTHER+"',DateTRefused=CURDATE() WHERE Host='"+HOST+"'");
			},x => InKeys(x,form => Press(form,"butAccept_Click"))) { Permission=EnumPermType.SecurityAdmin },
			new TrialAction("A server's key is removed",ArrangeKey,x => InKeys(x,form => Press(form,"butRemove_Click"))) { Permission=EnumPermType.SecurityAdmin },
			new TrialAction("A replication server is added",x => ClearReplication(),x => InReplication(x,form => {
				x.Windows[nameof(FormReplicationEdit)]=formEdit => {
					Type(formEdit,"textDescript","server-one");
					Type(formEdit,"textServerId","71");
					Get<OpenPmsDental.UI.CheckBox>(formEdit,"checkTempTablesAllowedServer").Checked=true;
					Press(formEdit,"butSave_Click");
				};
				Press(form,"butAdd_Click");
			})) { Permission=EnumPermType.ReplicationSetup },
			new TrialAction("A replication server is changed",ArrangeReplication,x => InReplication(x,form => {
				x.Windows[nameof(FormReplicationEdit)]=formEdit => {
					Type(formEdit,"textDescript","server-two");
					Get<OpenPmsDental.UI.CheckBox>(formEdit,"checkUpdateBlocked").Checked=true;
					Press(formEdit,"butSave_Click");
				};
				Press(form,"gridMain_CellDoubleClick",form,Click(0));
			})) { Permission=EnumPermType.ReplicationSetup },
			new TrialAction("The report server of the replication is deleted",x => {
				ArrangeReplication(x);
				Prefs.UpdateLong(PrefName.ReplicationUserQueryServer,x.Keys["server"]);
				Prefs.RefreshCache();
			},x => InReplication(x,form => {
				x.Windows[nameof(FormReplicationEdit)]=formEdit => Press(formEdit,"butDelete_Click");
				Press(form,"gridMain_CellDoubleClick",form,Click(0));
			})) { Permission=EnumPermType.ReplicationSetup },
			new TrialAction("The ranges of the replication servers are set",x => {
				ArrangeReplication(x);
				ReplicationServers.Insert(new ReplicationServer { Descript="server-three",ServerId=73 });
				ReplicationServers.RefreshCache();
			},x => InReplication(x,form => Press(form,"butSetRanges_Click"))) { Permission=EnumPermType.ReplicationSetup },
			#endregion SSH host keys and replication

			#region Maintenance
			new TrialAction("Old entries of the Audit Trail are deleted",ArrangeOldEntries,x => DeleteOldEntries(x,DateTime.Today.AddDays(-900))) { Permission=EnumPermType.SecurityAdmin },
			new TrialAction("Entries of the last 12 months are not deleted",ArrangeOldEntries,x => DeleteOldEntries(x,DateTime.Today.AddYears(-1))) { Permission=EnumPermType.SecurityAdmin,
				ChangesNothing="the day is too recent" },
			new TrialAction("Old entries are not deleted by a user without the Backup permission",x => {
				ArrangeOldEntries(x);
				x.Keys["user"]=NewUser(NewGroup("Without Backup ",EnumPermType.SecurityAdmin));
			},x => {
				SignInAs(x.Keys["user"]);
				DeleteOldEntries(x,DateTime.Today.AddDays(-900));
			}) { Permission=EnumPermType.SecurityAdmin,ChangesNothing="Backup is needed too" },
			Check(nameof(DatabaseMaintenances.ClinicNumMissingInvalid),x => {
				Patient patient=Rows.NewPatient();
				DataCore.NonQ("UPDATE patient SET ClinicNum=6999999 WHERE PatNum="+POut.Long(patient.PatNum));
			}),
			Check(nameof(DatabaseMaintenances.GroupPermissionInvalidNewerDays),x => {
				ArrangeUser(x);
				DataCore.NonQ("UPDATE grouppermission SET NewerDays=-5 WHERE UserGroupNum="+POut.Long(x.Keys["group"]));
			}),
			Check(nameof(DatabaseMaintenances.PreferenceInsBillingProv),x => DataCore.NonQ("UPDATE preference SET ValueString='6999999' WHERE PrefName='InsBillingProv'")),
			Check(nameof(DatabaseMaintenances.PreferencePracticeProv),x => DataCore.NonQ("UPDATE preference SET ValueString='' WHERE PrefName='PracticeDefaultProv'")),
			Check(nameof(DatabaseMaintenances.ProviderWithInvalidFeeSched),x => {
				ArrangeProvider(x);
				DataCore.NonQ("UPDATE provider SET FeeSched=6999999 WHERE ProvNum="+POut.Long(x.Keys["provider"]));
			}),
			Check(nameof(DatabaseMaintenances.UserodInvalidClinicNum),x => {
				ArrangeUser(x);
				DataCore.NonQ("UPDATE userod SET ClinicNum=6999991 WHERE UserNum="+POut.Long(x.Keys["user"]));
			}),
			Check(nameof(DatabaseMaintenances.UserodInvalidRestrictedClinic),x => {
				ArrangeUser(x);
				DataCore.NonQ("UPDATE userod SET ClinicIsRestricted=1 WHERE UserNum="+POut.Long(x.Keys["user"]));//without a default clinic
				DataCore.NonQ("INSERT INTO userclinic (UserNum,ClinicNum) VALUES ("+POut.Long(x.Keys["user"])+","+POut.Long(Rows.CLINIC)+")");
			}),
			Check(nameof(DatabaseMaintenances.ProviderMissingFromDB),x => {
				Patient patient=Rows.NewPatient();
				Procedure procedure=ProcedureT.CreateProcedure(patient,"D0120",ProcStat.C,"",50);
				DataCore.NonQ("UPDATE procedurelog SET ProvNum=6999998 WHERE ProcNum="+POut.Long(procedure.ProcNum));
			}),
			#endregion Maintenance
		};

		///<summary>What needs no setup: a program does it in passing, for whoever is signed in.</summary>
		private static readonly TrialAction[] _arrayInPassing=new[] {
			//An electronic prescription and Billing ask for their own permission; a transfer of files over SFTP for none.
			new TrialAction("The provider of an unknown prescriber",x => { },x => {
				//As the download of electronic prescriptions, which has no window.
				long provNum=SecurityCalls.IsOn() ? ProviderSaves.EnsureErxUnknown() : Providers.Insert(new Provider { Abbr="UNK",FName="ERX",LName="UNKNOWN",IsHidden=true });
				x.SayKey("The provider","provider",provNum);
			}) { Permission=EnumPermType.ChartModule },
			new TrialAction("A clinic's billing defaults are changed",ArrangeClinicOfTheRestricted,x => {
				BillingDefaultsSettings billingDefaultsSettings=BillingDefaultsByClinic.GetSettings(x.Keys["clinic"]);
				BillingDefaultsSettings billingDefaultsSettingsOld=BillingDefaultsByClinic.GetSettings(x.Keys["clinic"]);
				billingDefaultsSettings.UsePracticeDefaults=false;
				billingDefaultsSettings.EmailBody="An example text.";
				x.Say("Saved",BillingDefaultsByClinic.SaveSettings(billingDefaultsSettings,billingDefaultsSettingsOld));
				SecurityAreaL.SetInvalid(InvalidType.ClinicPrefs);//as Billing Defaults does
			}) { Permission=EnumPermType.Billing },
			new TrialAction("The key of a new server is stored",ArrangeNoKeys,x => {
				SshHostKeys.InsertFirstUse(HOST,22,"ssh-ed25519",FINGERPRINT);
			}),
			new TrialAction("Another key of a server is refused and noted",ArrangeKey,x => SshHostKeys.RecordRefused(HOST,22,"ssh-ed25519",FINGERPRINT_OTHER)),
		};

		///<summary>The checks last: they put right what other actions need wrong.</summary>
		public static readonly TrialAction[] Actions=_arrayProviders.Select(x => ForAdministrator(x,EnumPermType.ProviderEdit)).Concat(_arrayClinics.Select(x => ForAdministrator(x,EnumPermType.ClinicEdit)))
			.Concat(_arrayInPassing).Concat(_arrayServers.Select(x => ForAdministrator(x,EnumPermType.Setup))).ToArray();

		private static TrialAction ForAdministrator(TrialAction trialAction,EnumPermType enumPermType) {
			trialAction.User=TrialUser.Administrator;
			trialAction.Permission=trialAction.Permission==EnumPermType.None ? enumPermType : trialAction.Permission;
			return trialAction;
		}

		private static TrialAction Check(string check,Action<TrialContext> arrange) {
			return new TrialAction("Database Maintenance fixes "+check,x => {
				arrange(x);
				RefreshCaches();
				Prefs.RefreshCache();
			},x => {
				MethodInfo methodInfo=typeof(DatabaseMaintenances).GetMethod(check)!;
				try {
					x.Say("The window's text",methodInfo.Invoke(null,methodInfo.GetParameters().Length==2 ? new object[] { true,DbmMode.Fix } : new object[] { true,DbmMode.Fix,0L }));
					DatabaseMaintenances.UpdateDateLastRun(check);//as the window does
				}
				catch(TargetInvocationException ex) when(ex.InnerException!=null) {
					System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(ex.InnerException).Throw();
				}
			});
		}

		private static void ReadProvider(TrialContext x) {
			x.Kept["provider"]=Providers.GetProvFromDb(x.Keys["provider"]);
		}

		///<summary>Edit Provider with the provider as ReadProvider found them, as a window that was open since then.</summary>
		private static void ChangeProviderAsRead(TrialContext x) {
			x.Windows[nameof(FormProvEdit)]=form => {
				Type(form,"textSuffix","DMD");
				Press(form,"butSave_Click");
			};
			using FormProvEdit formProvEdit=new FormProvEdit { ProviderCur=(Provider)x.Kept["provider"] };
			x.Say("Edit Provider",formProvEdit.ShowDialog());
			if(!SecurityCalls.IsOn()) {//as Provider Setup, from which the window is opened
				SecurityLogs.MakeLogEntry(EnumPermType.ProviderEdit,0,"Provider: "+formProvEdit.ProviderCur.Abbr+" edited.",formProvEdit.ProviderCur.ProvNum,SecurityLogs.LogSource,DateTime.MinValue);
			}
		}

		private static void ArrangeOldEntries(TrialContext x) {
			for(int i=0;i<3;i++) {
				DataCore.NonQ("INSERT INTO securitylog (PermType,UserNum,LogDateTime,LogText,PatNum,CompName) VALUES ("+POut.Int((int)EnumPermType.Setup)+",0,CURDATE()-INTERVAL "+(900+i)+" DAY,'An old entry',0,'TRIAL')");
			}
		}

		///<summary>Backup, Remove Old Data, after the window's own question about the day and the permissions: a refusal is the API's, or that of the program's delete.</summary>
		private static void DeleteOldEntries(TrialContext x,DateTime date) {
			try {
				x.Say("Deleted",SecurityCalls.IsOn() ? OldSecurityLogs.DeleteUpTo(date,y => { }) : SecurityLogs.DeleteBeforeDateInclusive(date));
			}
			catch(ApplicationException ex) {
				x.Say("Refused",ex.Message);
			}
			catch(OpenPmsDentalBusiness.Api.ApiException ex) {
				x.Say("Refused",ex.Status==403 ? SecurityLogs.GetDeleteRefusal(date,DatabaseTime.Instance) : SecurityAreaL.GetText(ex));//the window asks first, in these words, and sends nothing
			}
		}

		private static void AddProvider(TrialContext x,long provNumBefore) {
			InProviders(x,form => {
				string abbr=NewName("NP");
				x.Windows[nameof(FormProvEdit)]=formProvEdit => {
					Type(formProvEdit,"textAbbr",abbr);
					Type(formProvEdit,"textLName","Example");
					Type(formProvEdit,"textFName","Nia");
					Press(formProvEdit,"butSave_Click");
				};
				if(provNumBefore!=0) {
					SelectProvider(form,provNumBefore);
				}
				Press(form,"butAdd_Click");
			});
		}

		private static void ArrangeSchool(TrialContext x) {
			SchoolClass schoolClass=new SchoolClass { GradYear=2040,Descript="Example" };
			SchoolClasses.Insert(schoolClass);
			SchoolClasses.RefreshCache();
			x.Keys["class"]=schoolClass.SchoolClassNum;
			Prefs.UpdateBool(PrefName.EasyHideDentalSchools,false);
			Prefs.UpdateLong(PrefName.SecurityGroupForStudents,NewGroup("Students "));
			Prefs.RefreshCache();
		}

		///<summary>Provider Setup of a dental school, with the students of the class.</summary>
		private static void InStudents(TrialContext x,Action<Form> action) {
			InProviders(x,form => {
				Get<RadioButton>(form,"radioStudents").Checked=true;
				Get<OpenPmsDental.UI.ComboBox>(form,"comboClass").SelectedIndex=Get<List<SchoolClass>>(form,"_listSchoolClasses").FindIndex(y => y.SchoolClassNum==x.Keys["class"])+1;
				Press(form,"radioStudents_Click");
				action(form);
			});
		}

		private static void ArrangeSpecialty(TrialContext x) {
			ArrangeClinic(x);
			x.Keys["specialty"]=DefT.CreateDefinition(DefCat.ClinicSpecialty,NewName("Specialty ")).DefNum;
			Defs.RefreshCache();
		}

		private static void ArrangeNoKeys(TrialContext x) {
			DataCore.NonQ("DELETE FROM sshhostkey WHERE Host='"+HOST+"'");
		}

		private static void ArrangeKey(TrialContext x) {
			ArrangeNoKeys(x);
			x.Keys["key"]=SshHostKeys.InsertFirstUse(HOST,22,"ssh-ed25519",FINGERPRINT).SshHostKeyNum;
		}

		private static void InKeys(TrialContext x,Action<Form> action) {
			x.Windows[nameof(FormSshHostKeys)]=form => {
				Select(form,"gridMain",Find<SshHostKey>(form,"gridMain",y => y.Host==HOST));
				Press(form,"gridMain_CellClick",form,Click(0));
				action(form);
			};
			using FormSshHostKeys formSshHostKeys=new FormSshHostKeys();
			formSshHostKeys.ShowDialog();
		}

		private static void ClearReplication() {
			DataCore.NonQ("DELETE FROM replicationserver");
			ReplicationServers.RefreshCache();
		}

		private static void ArrangeReplication(TrialContext x) {
			ClearReplication();
			x.Keys["server"]=ReplicationServers.Insert(new ReplicationServer { Descript="server-one",ServerId=71 });
			ReplicationServers.RefreshCache();
		}

		private static void InReplication(TrialContext x,Action<Form> action) {
			x.Windows[nameof(FormReplicationSetup)]=action;
			using FormReplicationSetup formReplicationSetup=new FormReplicationSetup();
			formReplicationSetup.ShowDialog();
			if(!SecurityCalls.IsOn()) {//as the menu
				SecurityLogs.MakeLogEntry(EnumPermType.ReplicationSetup,0,"Replication setup.");
			}
		}
	}
}
