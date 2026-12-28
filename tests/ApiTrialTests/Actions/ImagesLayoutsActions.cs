// The Images area: the layouts of sheets and eForms in Setup (docs/specs/api-images-forms.md; port note MA-ROUTE-FORMS).
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Windows.Forms;
using System.Xml.Serialization;
using OpenPmsDental;
using OpenPmsDental.UI;
using OpenPmsDentalBusiness;
using UnitTestsCore;
using static ApiTrialTests.Actions.ImagesWindows;
using static ApiTrialTests.WindowParts;

namespace ApiTrialTests.Actions {
	public static class ImagesLayoutsActions {
		private const string LAYOUT="Consent for a crown";

		public static readonly TrialAction[] Actions=new[] {
			#region Sheets
			Setup("A sheet layout is made",x => { },x => {
				x.Windows[nameof(FormSheetDef)]=form => {
					OpenPmsDental.UI.ListBox listBox=Get<OpenPmsDental.UI.ListBox>(form,"listSheetType");
					SelectRow(form,"listSheetType",Enumerable.Range(0,listBox.Items.Count).First(y => (SheetTypeEnum)listBox.Items.GetObjectAt(y)==SheetTypeEnum.PatientForm));
					Type(form,"textDescription",LAYOUT);
					Press(form,"butSave_Click");
				};
				x.Windows[nameof(FormSheetDefEdit)]=form => Press(form,"butSave_Click");
				InSheetDefs(x,form => Press(form,"butNew_Click"));
			}),
			Setup("A sheet layout of the program is copied",x => { },x => InSheetDefs(x,form => {
				SelectLayout(form,"grid1",y => y.SheetType==SheetTypeEnum.LabSlip);
				Press(form,"butCopy_Click");
			})),
			Setup("The medical history of the program is copied, with its warning",x => { },x => InSheetDefs(x,form => {
				SelectLayout(form,"grid1",y => y.SheetType==SheetTypeEnum.MedicalHistory);
				Press(form,"butCopy_Click");
			})),
			Setup("A sheet layout is duplicated",ArrangeSheetDef,x => InSheetDefs(x,form => {
				SelectLayout(form,"grid2",y => y.SheetDefNum==x.Keys["layout"]);
				Press(form,"butCopy2_Click");
			})),
			Setup("A field of a sheet layout is moved and one is taken off",ArrangeSheetDef,x => InSheetDef(x,form => {
				SheetDef sheetDef=Get<SheetDef>(form,"SheetDef_");
				sheetDef.SheetFieldDefs.Single(y => y.FieldType==SheetFieldType.InputField).XPos+=40;
				sheetDef.SheetFieldDefs.RemoveAll(y => y.FieldType==SheetFieldType.CheckBox);
				Press(form,"butSave_Click");
			})),
			Setup("A field is added to a sheet layout, and its name changed",ArrangeSheetDef,x => InSheetDef(x,form => {
				SheetDef sheetDef=Get<SheetDef>(form,"SheetDef_");
				sheetDef.Description="Consent for a bridge";
				sheetDef.SheetFieldDefs.Add(new SheetFieldDef(SheetFieldType.SigBox,20,700,364,81) { FieldName="",FontName="Arial",FontSize=9,RadioButtonGroup="",RadioButtonValue="",
					ReportableName="",UiLabelMobile="",UiLabelMobileRadioButton="",Language="",IsNew=true });
				Press(form,"butSave_Click");
			})),
			Setup("A sheet layout is opened and saved unchanged",ArrangeSheetDef,x => InSheetDef(x,form => Press(form,"butSave_Click"))),
			Setup("A sheet layout is deleted",ArrangeSheetDef,x => InSheetDef(x,form => Press(form,"butDelete_Click"))),
			Setup("A sheet layout that is the default for prescriptions is deleted",x => {
				ArrangeSheetDef(x);
				Prefs.UpdateLong(PrefName.SheetsDefaultRx,x.Keys["layout"]);
			},x => InSheetDef(x,form => Press(form,"butDelete_Click"))),
			new TrialAction("A sheet layout that somebody else changed is saved",ArrangeSheetDef,x => {
				x.Windows[nameof(FormSheetDefEdit)]=form => {
					Get<SheetDef>(form,"SheetDef_").Description="Mine";
					Press(form,"butSave_Click");
				};
				using FormSheetDefEdit formSheetDefEdit=(FormSheetDefEdit)x.Kept["window"];
				x.Say("Closed with",formSheetDefEdit.ShowDialog());
			}) { User=TrialUser.Administrator,Permission=EnumPermType.Setup,Read=x => x.Kept["window"]=new FormSheetDefEdit(GetSheetDef(x)),Between=x => {
				SheetDef sheetDef=GetSheetDef(x);
				sheetDef.Description="Theirs";
				sheetDef.RevID++;
				SheetDefs.InsertOrUpdate(sheetDef);
			} },
			new TrialAction("A dashboard of the old kind is opened",x => {
				x.Keys["widget"]=SheetDefT.CreateSheetDef(SheetTypeEnum.PatientDashboardWidget,"The widget").SheetDefNum;
				SheetDef sheetDef=new SheetDef(SheetTypeEnum.PatientDashboard) { Description="My dashboard",FontName="Arial",FontSize=9,Width=400,Height=600,IsNew=true,SheetFieldDefs=new List<SheetFieldDef>() };
				sheetDef.SheetFieldDefs.Add(new SheetFieldDef(SheetFieldType.Special,0,0,400,600) { FieldName="",FieldValue=x.Keys["widget"].ToString(),FontName="Arial",FontSize=9,IsNew=true });
				x.Keys["layout"]=SheetDefs.InsertOrUpdate(sheetDef);
				long userNum=Security.CurUser.UserNum;
				UserOdPrefs.DeleteForValueString(userNum,UserOdFkeyType.Dashboard,"");
				UserOdPrefs.Insert(new UserOdPref { UserNum=userNum,FkeyType=UserOdFkeyType.Dashboard,Fkey=x.Keys["layout"],ValueString="",ClinicNum=0 });
				Cache.Refresh(InvalidType.Sheets,InvalidType.UserOdPrefs);
			},x => {
				UserOdPref userOdPref=UserOdPrefs.GetByUserAndFkeyType(Security.CurUser.UserNum,UserOdFkeyType.Dashboard).Single();
				SheetDef? sheetDef=(SheetDef?)typeof(FormOpenDental).GetMethod("GetUserDashboard",BindingFlags.Static|BindingFlags.NonPublic)!.Invoke(null,new object[] { userOdPref });
				x.Say("It shows",sheetDef?.Description);
			}),
			#endregion Sheets

			#region eForms
			Setup("An eForm layout is made from a blank one",ArrangeEFormDef,x => {
				OnFrm(x,nameof(FrmEFormPicker),frm => Press(frm,"butBlank_Click"));
				OnFrm(x,nameof(FrmEFormDefEdit),frm => {
					((FrmEFormDefEdit)frm).EFormDefCur.Description="Pets at home";
					Press(frm,"butSave_Click");
				});
				InEFormDefs(x,frm => Press(frm,"butAdd_Click"));
			}),
			Setup("An eForm layout is made from the program's own",ArrangeEFormDef,x => {
				OnFrm(x,nameof(FrmEFormPicker),frm => {
					SelectRow(frm,"listMain",0);
					Press(frm,"butOK_Click");
				});
				OnFrm(x,nameof(FrmEFormDefEdit),frm => Press(frm,"butSave_Click"));
				InEFormDefs(x,frm => Press(frm,"butAdd_Click"));
			}),
			Nothing("A new eForm layout is given up",ArrangeEFormDef,x => {
				OnFrm(x,nameof(FrmEFormPicker),frm => Press(frm,"butBlank_Click"));
				OnFrm(x,nameof(FrmEFormDefEdit),frm => ((FrmEFormDefEdit)frm).IsDialogCancel=true);
				InEFormDefs(x,frm => Press(frm,"butAdd_Click"));
				x.Say("Layouts of that name",EFormDefs.GetDeepCopy().Count(y => y.Description=="Form"));
			},"the window is closed without Save"),
			Setup("An eForm layout gets another text and a new field",ArrangeEFormDef,x => {
				OnFrm(x,"FrmEFormTextBoxEdit",frm => {
					SetText(frm,"textLabel","Allergies");
					Press(frm,"butSave_Click");
				});
				InEFormDef(x,frm => {
					((FrmEFormDefEdit)frm).EFormDefCur.Description="Health history, second edition";
					Press(frm,"butTextField_Click");
					Press(frm,"butSave_Click");
				});
			}),
			Setup("A field is added to an eForm layout, which is then given up",ArrangeEFormDef,x => {
				OnFrm(x,"FrmEFormTextBoxEdit",frm => {
					SetText(frm,"textLabel","Not to be stored");
					Press(frm,"butSave_Click");
				});
				InEFormDef(x,frm => {
					Press(frm,"butTextField_Click");
					((FrmEFormDefEdit)frm).IsDialogCancel=true;
				});
				x.Say("Fields",EFormFieldDefs.GetForEFormDef(x.Keys["layout"]).Count);
			}),
			Setup("An eForm layout with translations is duplicated",ArrangeEFormDef,x => InEFormDefs(x,frm => {
				SelectRow(frm,"gridMain",GetEFormDefRow(x));
				Press(frm,"butDuplicate_Click");
			})),
			Setup("An eForm layout is deleted",ArrangeEFormDef,x => InEFormDef(x,frm => Press(frm,"butDelete_Click"))),
			Setup("An eForm layout that somebody else changes meanwhile is saved",ArrangeEFormDef,x => InEFormDef(x,frm => {
				DataCore.NonQ("UPDATE eformdef SET Description='Theirs',RevID=RevID+1 WHERE EFormDefNum="+POut.Long(x.Keys["layout"]));//the other computer, while the designer is open
				((FrmEFormDefEdit)frm).EFormDefCur.Description="Mine";
				Press(frm,"butSave_Click");
			})),
			Setup("Two eForm layouts are imported, and a file that is none",x => { },x => {
				List<string> listPaths=new List<string>();
				foreach(EnumEFormInternalType enumEFormInternalType in new[] { EnumEFormInternalType.Consent,EnumEFormInternalType.HIPPA }) {
					EFormDef eFormDef=EFormInternal.GetEFormDef(enumEFormInternalType);
					eFormDef.Description="Imported "+enumEFormInternalType;
					listPaths.Add(Path.Combine(x.Folder,enumEFormInternalType+".xml"));
					using StreamWriter streamWriter=new StreamWriter(listPaths.Last());//as Export
					new XmlSerializer(typeof(EFormDef)).Serialize(streamWriter,eFormDef);
				}
				listPaths.Add(Path.Combine(x.Folder,"Not a layout.xml"));
				File.WriteAllText(listPaths.Last(),"<nothing/>");
				x.Say("Imported",EFormDefImport.ImportFiles(listPaths).GetSummary());
			}),
			//The last: it takes away the layouts of the start, as in a practice that never opened the window.
			Setup("The list of eForm layouts is opened for the first time",x => {
				DataCore.NonQ("DELETE FROM eformdef");
				DataCore.NonQ("DELETE FROM eformfielddef WHERE EFormDefNum>0");//a field without a layout, which only one side has (FORMS 10), is no part of this action
				DataCore.NonQ("DELETE FROM eclipboardsheetdef");
				Cache.Refresh(InvalidType.Sheets);
			},x => InEFormDefs(x,frm => x.Say("Layouts",Get<List<EFormDef>>(frm,"_listEFormDefs").Count))),
			#endregion eForms
		};

		#region Rows
		private static TrialAction Setup(string name,Action<TrialContext> arrange,Action<TrialContext> act) {
			return new TrialAction(name,arrange,act) { User=TrialUser.Administrator,Permission=EnumPermType.Setup };
		}

		private static TrialAction Nothing(string name,Action<TrialContext> arrange,Action<TrialContext> act,string why) {
			TrialAction trialAction=Setup(name,arrange,act);
			trialAction.ChangesNothing=why;
			return trialAction;
		}

		private static void ArrangeSheetDef(TrialContext trialContext) {
			SheetDef sheetDef=new SheetDef(SheetTypeEnum.PatientForm) { Description=LAYOUT,FontName="Arial",FontSize=9,Width=850,Height=1100,IsNew=true,SheetFieldDefs=new List<SheetFieldDef>() };
			sheetDef.SheetFieldDefs.Add(SheetFieldDef.NewStaticText("I agree to the crown.",9,"Arial",false,20,20,400,30));
			sheetDef.SheetFieldDefs.Add(SheetFieldDef.NewInput("misc",9,"Arial",false,20,80,200,30));
			sheetDef.SheetFieldDefs.Add(SheetFieldDef.NewCheckBox("misc",20,140,11,11));
			sheetDef.SheetFieldDefs.ForEach(x => x.IsNew=true);
			trialContext.Keys["layout"]=SheetDefs.InsertOrUpdate(sheetDef);
			SheetDefs.RefreshCache();
			SheetFieldDefs.RefreshCache();
		}

		private static SheetDef GetSheetDef(TrialContext trialContext) {
			SheetDefs.RefreshCache();
			SheetFieldDefs.RefreshCache();
			SheetDef sheetDef=SheetDefs.GetSheetDef(trialContext.Keys["layout"]);
			SheetDefs.GetFieldsAndParameters(sheetDef);
			return sheetDef;
		}

		private static void ArrangeEFormDef(TrialContext trialContext) {
			EFormDef eFormDef=EFormDefT.CreateEFormDef(EnumEFormType.PatientForm,"Health history");
			trialContext.Keys["layout"]=eFormDef.EFormDefNum;
			foreach((string label,EnumEFormFieldType fieldType,int itemOrder) in new[] { ("Medications",EnumEFormFieldType.TextField,0),("I smoke",EnumEFormFieldType.CheckBox,1) }) {
				long eFormFieldDefNum=EFormFieldDefs.Insert(new EFormFieldDef { EFormDefNum=eFormDef.EFormDefNum,FieldType=fieldType,ValueLabel=label,ItemOrder=itemOrder,FontScale=100,DbLink="",
					PickListVis="",PickListDb="",ConditionalParent="",ConditionalValue="",ReportableName="" });
				LanguagePats.Insert(new LanguagePat { EFormFieldDefNum=eFormFieldDefNum,Language="spa",Translation=itemOrder==0 ? "Medicamentos" : "Fumo",PrefName="" });
			}
			Cache.Refresh(InvalidType.Sheets);
			LanguagePats.RefreshCache();
		}
		#endregion Rows

		#region Windows
		private static void InSheetDefs(TrialContext trialContext,Action<Form> action) {
			trialContext.Windows[nameof(FormSheetDefs)]=action;
			using FormSheetDefs formSheetDefs=new FormSheetDefs();
			formSheetDefs.ShowDialog();
		}

		private static void InSheetDef(TrialContext trialContext,Action<Form> action) {
			trialContext.Windows[nameof(FormSheetDefEdit)]=action;
			InSheetDefs(trialContext,form => {
				SelectLayout(form,"grid2",x => x.SheetDefNum==trialContext.Keys["layout"]);
				Press(form,"grid2_CellDoubleClick",form,null);
			});
		}

		private static void SelectLayout(Form form,string grid,Func<SheetDef,bool> funcIsIt) {
			SelectRow(form,grid,Get<GridOD>(form,grid).ListGridRows.FindIndex(x => funcIsIt((SheetDef)x.Tag)));
		}

		private static int GetEFormDefRow(TrialContext trialContext) {
			return EFormDefs.GetFindIndex(x => x.EFormDefNum==trialContext.Keys["layout"]);
		}

		///<summary>The list as a practice without the settings of the API has it: those are another window's trial.</summary>
		private static void InEFormDefs(TrialContext trialContext,Action<object> action) {
			OnFrm(trialContext,nameof(FrmEFormDefs),action);
			new FrmEFormDefs(null,null).ShowDialog();
		}

		private static void InEFormDef(TrialContext trialContext,Action<object> action) {
			OnFrm(trialContext,nameof(FrmEFormDefEdit),action);
			InEFormDefs(trialContext,frm => Press(frm,"grid_CellDoubleClick",frm,new WpfControls.UI.GridClickEventArgs(0,GetEFormDefRow(trialContext),System.Windows.Input.MouseButton.Left)));
		}
		#endregion Windows
	}
}
