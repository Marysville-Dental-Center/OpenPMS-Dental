// The Images area (docs/specs/api-images-forms.md; port note MA-ROUTE-FORMS): sheets and eForms of patients. Images and mounts are in ImagesActions, layouts in
// ImagesLayoutsActions, screenings, letters and EOBs in ImagesScreensActions.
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
using OpenPmsDentalBusiness.Api.ImagesArea;
using UnitTestsCore;
using static ApiTrialTests.Actions.ImagesWindows;
using static ApiTrialTests.WindowParts;

namespace ApiTrialTests.Actions {
	public static class ImagesFormsActions {
		private const string CHANGED="There have been changes to this";

		public static readonly TrialAction[] Actions=new[] {
			#region A sheet is filled in
			new TrialAction("A new sheet is filled in, signed and saved",Arrange,x => {
				x.Windows[nameof(FormSheetFillEdit)]=form => {
					Answer(form,"Penicillin");
					Click(form,30,90);
					Sign(form,"sig1");
					Press(form,"butOK_Click");
				};
				Sheet sheet=new Sheet { IsNew=true,PatNum=x.Keys["patient"],DateTimeSheet=DateTime.Today.AddHours(9),SheetType=SheetTypeEnum.PatientForm,Description="Consent",FontName="Arial",
					FontSize=9,Width=850,Height=1100,InternalNote="",Parameters=new List<SheetParameter> { new SheetParameter(true,"PatNum") { ParamValue=x.Keys["patient"] } } };
				sheet.SheetFields=new List<SheetField> { Field(SheetFieldType.InputField,"misc","",20,tabOrder:1),Field(SheetFieldType.CheckBox,"misc","",80),
					Field(SheetFieldType.SigBox,"sig1","",500) };
				using FormSheetFillEdit formSheetFillEdit=new FormSheetFillEdit { SheetCur=sheet };
				x.Say("Closed with",formSheetFillEdit.ShowDialog());
				x.SayKey("The sheet","sheet",sheet.SheetNum);
				SaySignatures(x,sheet.SheetNum);
			}) { OpenToAnybody=new[] { "saveSheet" } },
			new TrialAction("A new sheet of the program's own registration form is saved",Arrange,x => {
				x.Windows[nameof(FormSheetFillEdit)]=form => Press(form,"butOK_Click");
				Sheet sheet=FromLayout(SheetInternalType.PatientRegistration,x.Keys["patient"]);
				using FormSheetFillEdit formSheetFillEdit=new FormSheetFillEdit { SheetCur=sheet };
				x.Say("Closed with",formSheetFillEdit.ShowDialog());
				x.SayKey("The sheet","sheet",sheet.SheetNum);
			}) { OpenToAnybody=new[] { "saveSheet" } },
			new TrialAction("The answers of a sheet are changed",ArrangeSheet,x => InSheet(x,form => {
				Answer(form,"Latex");
				Click(form,30,90);
				Press(form,"butOK_Click");
			})) { Permission=EnumPermType.SheetEdit,DaysAgo=1 },
			new TrialAction("A line is drawn on a sheet and an old one erased",ArrangeSheet,x => InSheet(x,form => {
				Mouse(form,"panelMain_MouseDown",500,700);
				Mouse(form,"panelMain_MouseMove",510,710);
				Mouse(form,"panelMain_MouseUp",510,710);
				Get<OpenPmsDental.UI.CheckBox>(form,"checkErase").Checked=true;
				Mouse(form,"panelMain_MouseDown",292,292);
				Mouse(form,"panelMain_MouseMove",292,292);
				Mouse(form,"panelMain_MouseUp",292,292);
				Press(form,"butOK_Click");
			})) { Permission=EnumPermType.SheetEdit,DaysAgo=1 },
			new TrialAction("A sheet is signed",ArrangeSheet,x => {
				InSheet(x,form => {
					Sign(form,"sig2");
					Press(form,"butOK_Click");
				});
				SaySignatures(x,x.Keys["sheet"]);
			}) { Permission=EnumPermType.SheetEdit,DaysAgo=1 },
			new TrialAction("A sheet's description, date and note are changed, and nothing else",ArrangeSheet,x => InSheet(x,form => {
				Type(form,"textDescription","Consent for a crown");
				Type(form,"textDateTime",DateTime.Today.AddDays(-2).AddHours(14).ToString());
				Type(form,"textNote","Asked again by phone.");
				Press(form,"butOK_Click");
			})) { Permission=EnumPermType.SheetEdit,DaysAgo=1 },
			new TrialAction("A sheet is opened and saved unchanged",ArrangeSheet,x => InSheet(x,form => Press(form,"butOK_Click"))) { Permission=EnumPermType.SheetEdit,DaysAgo=1 },
			new TrialAction("A signed sheet's description is changed while it stays locked",ArrangeSigned,x => {
				InSheet(x,form => {
					Type(form,"textDescription","Consent, renamed");
					Press(form,"butOK_Click");
				});
				SaySignatures(x,x.Keys["sheet"]);
			}) { Permission=EnumPermType.SheetEdit,DaysAgo=1 },
			new TrialAction("An answer of a signed sheet is clicked on while it is locked",ArrangeSigned,x => InSheet(x,form => Answer(form,"Not to be stored"))) {
				Permission=EnumPermType.SheetEdit,DaysAgo=1,ChangesNothing="the sheet is locked" },
			new TrialAction("A signed sheet is unlocked and changed: the signature goes",ArrangeSigned,x => {
				InSheet(x,form => {
					Press(form,"butUnlock_Click");
					Answer(form,"Aspirin");
					Press(form,"butOK_Click");
				});
				SaySignatures(x,x.Keys["sheet"]);
			}) { Permission=EnumPermType.SheetEdit,DaysAgo=1 },
			new TrialAction("A signed sheet is unlocked, changed and signed again",ArrangeSigned,x => {
				InSheet(x,form => {
					Press(form,"butUnlock_Click");
					Answer(form,"Aspirin");
					Sign(form,"sig1");
					Press(form,"butOK_Click");
				});
				SaySignatures(x,x.Keys["sheet"]);
			}) { Permission=EnumPermType.SheetEdit,DaysAgo=1 },
			new TrialAction("A sheet goes to another patient",x => {
				ArrangeSigned(x);
				x.Keys["second"]=Rows.NewPatient(fName:"Jamie").PatNum;
			},x => {
				InSheet(x,form => {
					((FormSheetFillEdit)form).SheetCur.PatNum=x.Keys["second"];//what Change Patient does
					Press(form,"butOK_Click");
				});
				SaySignatures(x,x.Keys["sheet"]);
			}) { Permission=EnumPermType.SheetEdit,DaysAgo=1 },
			new TrialAction("An exam sheet is saved and stays open",x => ArrangeSheet(x,SheetTypeEnum.ExamSheet),x => InSheet(x,form => {
				Answer(form,"Within normal limits");
				Press(form,"butSave_Click");
			})) { Permission=EnumPermType.SheetEdit,DaysAgo=1 },
			new TrialAction("An exam sheet is saved, changed and saved again",x => ArrangeSheet(x,SheetTypeEnum.ExamSheet),x => InSheet(x,form => {
				Answer(form,"Within normal limits");
				Press(form,"butSave_Click");
				Answer(form,"Swelling on the left");
				Press(form,"butOK_Click");
			})) { Permission=EnumPermType.SheetEdit,DaysAgo=1 },
			new TrialAction("A sheet that asks for an answer is saved without it",x => {
				ArrangeSheet(x);
				DataCore.NonQ("UPDATE sheetfield SET IsRequired=1,FieldValue='' WHERE FieldType="+POut.Int((int)SheetFieldType.InputField)+" AND SheetNum="+POut.Long(x.Keys["sheet"]));
			},x => InSheet(x,form => Press(form,"butOK_Click"))) { Permission=EnumPermType.SheetEdit,DaysAgo=1,ChangesNothing="the window refuses it" },
			new TrialAction("A sheet is copied",ArrangeSigned,x => {
				x.Windows[nameof(FormSheetFillEdit)]=form => {
					Type(form,"textDescription","Consent, the second");
					Press(form,"butOK_Click");
				};
				InPatientForms(x,form => {
					SelectRow(form,"gridMain",0);
					Press(form,"butCopy_Click");
				});
			}) { OpenToAnybody=new[] { "saveSheet" } },
			new TrialAction("A sheet is changed whose layout puts a copy into Imaging",x => {
				Arrange(x);
				DataCore.NonQ("UPDATE definition SET ItemValue=CONCAT(ItemValue,'U') WHERE ItemValue NOT LIKE '%U%' AND DefNum="+POut.Long(ImagesActions.CATEGORY));
				Defs.RefreshCache();
				SheetDef sheetDef=SheetDefT.CreateSheetDef(SheetTypeEnum.PatientForm,"Consent with a copy");
				DataCore.NonQ("UPDATE sheetdef SET AutoCheckSaveImage=1,AutoCheckSaveImageDocCategory="+POut.Long(ImagesActions.CATEGORY)+" WHERE SheetDefNum="+POut.Long(sheetDef.SheetDefNum));
				SheetDefs.RefreshCache();
				x.Keys["sheet"]=NewSheet(x.Keys["patient"],sheetDefNum:sheetDef.SheetDefNum);
			},x => InSheet(x,form => {
				Answer(form,"Latex");
				Press(form,"butOK_Click");
			})) { Permission=EnumPermType.SheetEdit,DaysAgo=1 },
			new TrialAction("The Audit Trail says that a sheet was made into a PDF",ArrangeSheet,x => {
				Sheet sheet=Sheets.GetSheet(x.Keys["sheet"]);
				if(ImagesCalls.IsOn()) {//as the PDF button, which then opens the PDF outside of the program
					SheetSaves.LogOutput(sheet);
					ImagesModule.Settle();
					return;
				}
				SecurityLogs.MakeLogEntry(EnumPermType.SheetEdit,sheet.PatNum,sheet.Description+" from "+sheet.DateTimeSheet.ToShortDateString()+" pdf was created");
			}) { Permission=EnumPermType.SheetEdit,DaysAgo=1,OpenToAnybody=new[] { "logSheetOutput" } },//the PDF button asks for no permission
			new TrialAction("The description of an old sheet is changed",x => { },x => InSheet(x,form => {
				Type(form,"textDescription","Looked at again");
				Press(form,"butOK_Click");
			})) { KindsOf="sheet",Permission=EnumPermType.SheetEdit,User=TrialUser.Administrator },
			new TrialAction("An old sheet is deleted",x => {
				//One row can stand for more than one kind, and a deleted sheet's window has no Delete.
				DataCore.NonQ("UPDATE sheet SET IsDeleted=0 WHERE SheetNum="+POut.Long(x.Keys["sheet"]));
			},x => InSheet(x,form => Press(form,"butDelete_Click"))) { KindsOf="sheet",User=TrialUser.Administrator,Permission=EnumPermType.SheetDelete },
			#endregion A sheet is filled in

			#region The kiosk
			new TrialAction("A sheet is sent to the kiosk",ArrangeSheet,x => InSheet(x,form => {
				Answer(form,"Latex");
				Press(form,"butToKiosk_Click");
			})) { Permission=EnumPermType.SheetEdit,DaysAgo=1 },
			new TrialAction("Two new sheets go to the kiosk",x => {
				Arrange(x);
				x.Keys["layout1"]=SheetDefT.CreateCustomSheet(SheetInternalType.HIPAA).SheetDefNum;
				x.Keys["layout2"]=SheetDefT.CreateCustomSheet(SheetInternalType.FinancialAgreement).SheetDefNum;
			},x => {
				OnFrm(x,nameof(FrmSheetPicker),frm => {
					List<SheetDef> listSheetDefs=((FrmSheetPicker)frm).ListSheetDefs;
					SelectRow(frm,"listMain",listSheetDefs.FindIndex(y => y.SheetDefNum==x.Keys["layout1"]));
					SelectRow(frm,"listMain",listSheetDefs.FindIndex(y => y.SheetDefNum==x.Keys["layout2"]));
					Press(frm,"butKiosk_Click");
				});
				InPatientForms(x,form => Press(form,"butAddSheet_Click"));
			}) { OpenToAnybody=new[] { "createSheets" } },
			new TrialAction("The patient fills in and signs a sheet in the kiosk",x => ArrangeInKiosk(x,isSigned:false),x => {
				InSheet(x,form => {
					Answer(form,"Shellfish");
					Sign(form,"sig1");
					Press(form,"butOK_Click");
				},isInTerminal:true);
				SaySignatures(x,x.Keys["sheet"]);
			}),
			new TrialAction("The patient signs the second box of a signed sheet in the kiosk",x => ArrangeInKiosk(x,isSigned:true),x => {
				InSheet(x,form => {
					Sign(form,"sig2");
					Press(form,"butOK_Click");
				},isInTerminal:true);
				SaySignatures(x,x.Keys["sheet"]);
			}),
			new TrialAction("A sheet is signed on another computer while the patient fills it in",x => ArrangeInKiosk(x,isSigned:false),x => {
				InOpenSheet(x,form => {
					Answer(form,"Written after the signature");
					Press(form,"butOK_Click");
				});
				SaySignatures(x,x.Keys["sheet"]);
			}) { Permission=EnumPermType.SheetEdit,DaysAgo=1,Read=x => OpenSheet(x,isInTerminal:true),Between=x => {
				SignStored(x.Keys["sheet"],"sig1");
				DataCore.NonQ("UPDATE sheet SET DateTSheetEdited=NOW()+INTERVAL 1 MINUTE WHERE SheetNum="+POut.Long(x.Keys["sheet"]));
			} },
			new TrialAction("The kiosk is done with a patient's sheets",x => {
				ArrangeInKiosk(x,isSigned:false);
				DataCore.NonQ("UPDATE sheet SET ShowInTerminal=2 WHERE SheetNum="+POut.Long(NewSheet(x.Keys["patient"],description:"The second")));
			},x => Sheets.ClearFromTerminal(x.Keys["patient"])),
			#endregion The kiosk

			#region Many sheets, letters
			new TrialAction("The Treatment Finder keeps the letters it printed",x => {
				Arrange(x);
				x.Keys["second"]=Rows.NewPatient(fName:"Jamie").PatNum;
			},x => {
				List<Sheet> listSheets=new List<Sheet>();
				foreach(long patNum in new[] { x.Keys["patient"],x.Keys["second"] }) {//as FormRpTreatmentFinder, which then opens the letters outside of the program
					Sheet sheet=SheetUtil.CreateSheet(SheetsInternal.GetSheetDef(SheetInternalType.PatientLetter),patNum);
					SheetParameter.SetParameter(sheet,"PatNum",patNum);
					SheetFiller.FillFields(sheet);
					sheet.SheetFields.Sort(SheetFields.SortDrawingOrderLayers);
					SheetUtil.CalculateHeights(sheet);
					listSheets.Add(sheet);
				}
				Sheets.SaveNewSheetList(listSheets);
			}),
			new TrialAction("A referral letter with the finished procedures is kept as a PDF",x => {
				Arrange(x);
				x.Keys["procedure"]=ProcedureT.CreateProcedure(Patients.GetPat(x.Keys["patient"]),"D1110",ProcStat.C,"",100,DateTime.Today.AddDays(-1)).ProcNum;
				x.Keys["referral"]=ReferralT.CreateReferralWithoutRefAttach(0,fName:"Casey",lName:"Sample").ReferralNum;
			},x => {
				x.Windows[nameof(FormSheetFillEdit)]=form => {
					Sign(form,"sig1");
					Press(form,"butOK_Click");
				};
				Sheet sheet=new Sheet { IsNew=true,PatNum=x.Keys["patient"],DateTimeSheet=DateTime.Today.AddHours(9),SheetType=SheetTypeEnum.ReferralLetter,Description="Referral letter",
					FontName="Arial",FontSize=9,Width=850,Height=1100,InternalNote="",Parameters=SheetParameter.GetForType(SheetTypeEnum.ReferralLetter) };
				SheetParameter.SetParameter(sheet,"PatNum",x.Keys["patient"]);
				SheetParameter.SetParameter(sheet,"ReferralNum",x.Keys["referral"]);
				SheetParameter.SetParameter(sheet,"CompletedProcs",new List<Procedure> { Procedures.GetOneProc(x.Keys["procedure"],true) });
				sheet.SheetFields=new List<SheetField> { Field(SheetFieldType.StaticText,"","Please see the patient for tooth 30.",20),Field(SheetFieldType.Grid,"ReferralLetterProceduresCompleted","",80),
					Field(SheetFieldType.SigBox,"sig1","",500) };
				using FormSheetFillEdit formSheetFillEdit=new FormSheetFillEdit { SheetCur=sheet };
				x.Say("Closed with",formSheetFillEdit.ShowDialog());
				x.SayKey("The letter","sheet",sheet.SheetNum);
			//The program asks nothing for a new sheet. The API asks for the letter's PDF one of the permissions that show a patient (MA-ROUTE-IMAGES.md, Origin Sheet); this one stands for them.
			}) { Permission=EnumPermType.AppointmentsModule,OpenToAnybody=new[] { "saveSheet" } },
			#endregion Many sheets, letters

			#region A sheet is deleted, somebody else changed it
			new TrialAction("A sheet is deleted",ArrangeSheet,x => InSheet(x,form => Press(form,"butDelete_Click"))) {
				User=TrialUser.Administrator,Permission=EnumPermType.SheetDelete,DaysAgo=1 },
			new TrialAction("A sheet that is in the kiosk is deleted",x => ArrangeInKiosk(x,isSigned:false),x => InSheet(x,form => Press(form,"butDelete_Click"))) {
				User=TrialUser.Administrator,Permission=EnumPermType.SheetDelete,DaysAgo=1 },
			new TrialAction("A deleted sheet is restored",x => {
				ArrangeSheet(x);
				DataCore.NonQ("UPDATE sheet SET IsDeleted=1 WHERE SheetNum="+POut.Long(x.Keys["sheet"]));
			},x => InSheet(x,form => Press(form,"butRestore_Click"))) { Permission=EnumPermType.SheetEdit,DaysAgo=1 },
			new TrialAction("A sheet that somebody else changed is saved over",ArrangeSheet,x => InOpenSheet(x,form => {
				Answer(form,"Mine");
				Press(form,"butOK_Click");
			})) { Permission=EnumPermType.SheetEdit,DaysAgo=1,Read=x => OpenSheet(x),Between=ChangeSheetElsewhere },
			new TrialAction("A sheet that somebody else changed is left as it is",ArrangeSheet,x => {
				x.Answers[CHANGED]=DialogResult.Cancel;
				InOpenSheet(x,form => {
					Answer(form,"Mine");
					Press(form,"butOK_Click");
				});
			}) { Permission=EnumPermType.SheetEdit,DaysAgo=1,Read=x => OpenSheet(x),Between=ChangeSheetElsewhere,ChangesNothing="Cancel is pressed" },
			new TrialAction("A sheet that somebody else deleted is saved",ArrangeSheet,x => InOpenSheet(x,form => {
				Answer(form,"Mine");
				Press(form,"butOK_Click");
			})) { Permission=EnumPermType.SheetEdit,DaysAgo=1,Read=x => OpenSheet(x),Between=x => Sheets.Delete(x.Keys["sheet"],x.Keys["patient"]) },
			new TrialAction("Somebody without the permission opens a sheet and saves it",ArrangeSheet,x => InSheet(x,form => {
				Type(form,"textDescription","Not to be stored");
				Press(form,"butOK_Click");
			})) { User=TrialUser.NoPermission,ChangesNothing="OK is off for this user" },
			#endregion A sheet is deleted, somebody else changed it

			#region eForms
			new TrialAction("A new eForm is filled in and saved",Arrange,x => {
				EForm eForm=EForms.CreateEFormFromEFormDef(EFormInternal.GetEFormDef(EnumEFormInternalType.PatientRegistration),x.Keys["patient"],EnumEFormStatus.None);
				eForm.DateTimeShown=DateTime.Today.AddHours(9);
				EFormFiller.FillFields(eForm);
				EForms.TranslateFields(eForm,"");
				eForm.ListEFormFields.Single(y => y.ValueLabel=="Do you have dental insurance?").ValueString="No";
				InEForm(x,eForm,frm => Press(frm,"butSave_Click"));
				x.SayKey("The eForm","eform",eForm.EFormNum);
			}),
			new TrialAction("The answers of an eForm are changed",ArrangeEForm,x => InEForm(x,frm => {
				SetAnswer(frm,"Notes","Penicillin");
				Press(frm,"butSave_Click");
			})) { Permission=EnumPermType.EFormEdit,DaysAgo=1 },
			new TrialAction("An eForm is signed",ArrangeEForm,x => InEForm(x,frm => {
				SignEForm(frm);
				Press(frm,"butSave_Click");
			})) { Permission=EnumPermType.EFormEdit,DaysAgo=1 },
			new TrialAction("An eForm's description is changed",ArrangeEForm,x => InEForm(x,frm => {
				SetText(frm,"textDescription","Health history, renamed");
				Press(frm,"butSave_Click");
			})) { Permission=EnumPermType.EFormEdit,DaysAgo=1 },
			new TrialAction("An eForm is opened and saved unchanged",ArrangeEForm,x => InEForm(x,frm => Press(frm,"butSave_Click"))) { Permission=EnumPermType.EFormEdit,DaysAgo=1 },
			new TrialAction("An eForm goes to another patient",x => {
				ArrangeEForm(x);
				x.Keys["second"]=Rows.NewPatient(fName:"Jamie").PatNum;
			},x => InEForm(x,frm => {
				((FrmEFormFillEdit)frm).EFormCur.PatNum=x.Keys["second"];//what Change Patient does
				Press(frm,"butSave_Click");
			})) { Permission=EnumPermType.EFormEdit,DaysAgo=1 },
			new TrialAction("An eForm is saved and kept as an image",x => {
				ArrangeEForm(x);
				DataCore.NonQ("UPDATE eform SET SaveImageCategory="+POut.Long(ImagesActions.CATEGORY)+" WHERE EFormNum="+POut.Long(x.Keys["eform"]));
			},x => InEForm(x,frm => {
				SetAnswer(frm,"Notes","Penicillin");
				Press(frm,"butSaveImage_Click");
			})) { Permission=EnumPermType.EFormEdit,DaysAgo=1 },
			new TrialAction("An eForm is deleted",x => {
				ArrangeEForm(x);
				KeepEForm(x);
			},x => InEForm(x,frm => Press(frm,"butDelete_Click"))) { Permission=EnumPermType.EFormDelete,DaysAgo=1,ChangeBack=PutEFormBack },
			new TrialAction("An eForm that somebody else changed is saved over",ArrangeEForm,InOpenEForm) { Permission=EnumPermType.EFormEdit,DaysAgo=1,Read=OpenEForm,Between=ChangeEFormElsewhere },
			new TrialAction("An eForm that somebody else changed is left as it is",ArrangeEForm,x => {
				x.Answers[CHANGED]=DialogResult.Cancel;
				InOpenEForm(x);
			}) { Permission=EnumPermType.EFormEdit,DaysAgo=1,Read=OpenEForm,Between=ChangeEFormElsewhere,ChangesNothing="Cancel is pressed" },
			new TrialAction("An eForm that somebody else deleted is saved",ArrangeEForm,InOpenEForm) { Permission=EnumPermType.EFormEdit,DaysAgo=1,Read=OpenEForm,Between=x => {
				EFormFields.DeleteForForm(x.Keys["eform"]);
				EForms.Delete(x.Keys["eform"],x.Keys["patient"]);
			} },
			new TrialAction("The description of an old eForm is changed",x => { },x => InEForm(x,frm => {
				SetText(frm,"textDescription","Looked at again");
				Press(frm,"butSave_Click");
			})) { KindsOf="eform",User=TrialUser.Administrator,Permission=EnumPermType.EFormEdit },
			new TrialAction("An old eForm is deleted",KeepEForm,x => InEForm(x,frm => Press(frm,"butDelete_Click"))) { KindsOf="eform",User=TrialUser.Administrator,
				Permission=EnumPermType.EFormDelete,ChangeBack=PutEFormBack },
			#endregion eForms
		};

		public static readonly TrialRace[] Races=new[] {
			new TrialRace("Two save one sheet, each another answer",ArrangeSheet,x => SaveOver(x,"First"),x => SaveOver(x,"Second"),SaySheetAndLines) { Permission=EnumPermType.SheetEdit },
			new TrialRace("One signs a sheet while the other deletes it",ArrangeSheet,x => InSheet(x,form => {
				Sign(form,"sig1");
				Press(form,"butOK_Click");
			}),x => InSheet(x,form => Press(form,"butDelete_Click")),SaySheetAndLines) { User=TrialUser.Administrator,Permission=EnumPermType.SheetDelete },
			//No Permission: the button is on for everybody.
			new TrialRace("Two send a sheet of one patient to the kiosk",x => {
				ArrangeSheet(x);
				x.Keys["other"]=NewSheet(x.Keys["patient"],description:"The other");
			},x => InSheet(x,form => Press(form,"butToKiosk_Click")),x => InSheet(x,form => Press(form,"butToKiosk_Click"),key:"other"),
				x => x.Say("Places in the queue",string.Join(",",Sheets.GetForPatient(x.Keys["patient"]).Select(y => (int)y.ShowInTerminal).OrderBy(y => y)))),
			new TrialRace("Two save one eForm",ArrangeEForm,x => SaveEForm(x,"First"),x => SaveEForm(x,"Second"),x => {
				x.Say("Answers",EForms.GetEForm(x.Keys["eform"]).ListEFormFields.Count);
				Rows.SayLines(x);
			}) { Permission=EnumPermType.EFormEdit },
		};

		#region Rows
		private static void Arrange(TrialContext trialContext) {
			trialContext.Keys["patient"]=Rows.NewPatient().PatNum;
		}

		private static void ArrangeSheet(TrialContext trialContext) {
			ArrangeSheet(trialContext,SheetTypeEnum.PatientForm);
		}

		private static void ArrangeSheet(TrialContext trialContext,SheetTypeEnum sheetType) {
			Arrange(trialContext);
			trialContext.Keys["sheet"]=NewSheet(trialContext.Keys["patient"],sheetType,description:sheetType==SheetTypeEnum.ExamSheet ? "Exam" : "Consent");
		}

		private static void ArrangeSigned(TrialContext trialContext) {
			Arrange(trialContext);
			trialContext.Keys["sheet"]=NewSheet(trialContext.Keys["patient"],isSigned:true);
		}

		private static void ArrangeInKiosk(TrialContext trialContext,bool isSigned) {
			Arrange(trialContext);
			trialContext.Keys["sheet"]=NewSheet(trialContext.Keys["patient"],isSigned:isSigned);
			DataCore.NonQ("UPDATE sheet SET ShowInTerminal=1 WHERE SheetNum="+POut.Long(trialContext.Keys["sheet"]));
		}

		private static void ChangeSheetElsewhere(TrialContext trialContext) {
			DataCore.NonQ("UPDATE sheet SET Description='Changed elsewhere',DateTSheetEdited=NOW()+INTERVAL 1 MINUTE WHERE SheetNum="+POut.Long(trialContext.Keys["sheet"]));
		}

		///<summary>A sheet of one of the program's own layouts as Forms makes it.</summary>
		private static Sheet FromLayout(SheetInternalType sheetInternalType,long patNum) {
			Sheet sheet=SheetUtil.CreateSheet(SheetsInternal.GetSheetDef(sheetInternalType),patNum);
			SheetParameter.SetParameter(sheet,"PatNum",patNum);
			SheetFiller.FillFields(sheet);
			SheetUtil.CalculateHeights(sheet);
			sheet.IsNew=true;
			return sheet;
		}

		private static void ArrangeEForm(TrialContext trialContext) {
			Arrange(trialContext);
			EForm eForm=new EForm { FormType=EnumEFormType.PatientForm,PatNum=trialContext.Keys["patient"],DateTimeShown=DateTime.Today.AddDays(-1).AddHours(9),
				DateTEdited=DateTime.Today.AddDays(-1).AddHours(9),Description="Health history",MaxWidth=450 };
			trialContext.Keys["eform"]=EForms.Insert(eForm);
			AddEFormField(trialContext,EnumEFormFieldType.TextField,"Notes","None",0);
			AddEFormField(trialContext,EnumEFormFieldType.CheckBox,"I smoke","",1);
			AddEFormField(trialContext,EnumEFormFieldType.SigBox,"Signature","",2);
		}

		private static void KeepEForm(TrialContext trialContext) {
			trialContext.Kept["eform"]=EForms.GetEForm(trialContext.Keys["eform"]);
		}

		///<summary>The eForm's own date decides who may delete it.</summary>
		private static void PutEFormBack(TrialContext trialContext) {
			EForm eForm=(EForm)trialContext.Kept["eform"];
			OpenPmsDentalBusiness.Crud.EFormCrud.Insert(eForm,true);
			foreach(EFormField eFormField in eForm.ListEFormFields) {
				OpenPmsDentalBusiness.Crud.EFormFieldCrud.Insert(eFormField,true);
			}
		}

		private static void AddEFormField(TrialContext trialContext,EnumEFormFieldType fieldType,string label,string value,int itemOrder) {
			EFormFields.Insert(new EFormField { EFormNum=trialContext.Keys["eform"],PatNum=trialContext.Keys["patient"],FieldType=fieldType,ValueLabel=label,ValueString=value,ItemOrder=itemOrder,
				DbLink="",PickListVis="",PickListDb="",ConditionalParent="",ConditionalValue="",ReportableName="",Width=300,FontScale=100 });
		}

		private static void ChangeEFormElsewhere(TrialContext trialContext) {
			DataCore.NonQ("UPDATE eform SET Description='Changed elsewhere',DateTEdited=NOW()+INTERVAL 1 MINUTE WHERE EFormNum="+POut.Long(trialContext.Keys["eform"]));
		}

		private static void SaySheetAndLines(TrialContext trialContext) {
			SaySheet(trialContext);
			Rows.SayLines(trialContext);
		}

		private static void SaySheet(TrialContext trialContext) {
			Sheet sheet=Sheets.GetSheet(trialContext.Keys["sheet"]);
			trialContext.Say("Deleted",sheet.IsDeleted);
			trialContext.Say("Fields",sheet.SheetFields.Count);
			SaySignatures(trialContext,sheet.SheetNum);
		}
		#endregion Rows

		#region Windows
		private static void InPatientForms(TrialContext trialContext,Action<Form> action) {
			trialContext.Windows[nameof(FormPatientForms)]=action;
			using FormPatientForms formPatientForms=new FormPatientForms { PatNum=trialContext.Keys["patient"] };
			formPatientForms.ShowDialog();
		}

		private static void SaveOver(TrialContext trialContext,string answer) {
			InSheet(trialContext,form => {
				Answer(form,answer);
				Press(form,"butOK_Click");
			});
		}

		private static void InEForm(TrialContext trialContext,Action<object> action) {
			InEForm(trialContext,EForms.GetEForm(trialContext.Keys["eform"]),action);
			SayEForm(trialContext);
		}

		private static void InEForm(TrialContext trialContext,EForm eForm,Action<object> action) {
			OnFrm(trialContext,nameof(FrmEFormFillEdit),action);
			FrmEFormFillEdit frmEFormFillEdit=new FrmEFormFillEdit { EFormCur=eForm };
			trialContext.Say("Saved",frmEFormFillEdit.ShowDialog());
		}

		///<summary>What staff would see of a form that was saved. The program stores every answer in a new row, so the rows alone do not compare them.</summary>
		private static void SayEForm(TrialContext trialContext) {
			EForm? eForm=EForms.GetEForm(trialContext.Keys["eform"]);
			if(eForm==null) {
				trialContext.Say("The eForm","gone");
				return;
			}
			foreach(EFormField eFormField in eForm.ListEFormFields) {
				if(eFormField.FieldType!=EnumEFormFieldType.SigBox) {
					trialContext.Say(eFormField.ValueLabel,eFormField.ValueString);
					continue;
				}
				if(eFormField.ValueString.Length<2) {
					trialContext.Say(eFormField.ValueLabel,"none");
					continue;
				}
				using SignatureBoxWrapper signatureBoxWrapper=new SignatureBoxWrapper();
				signatureBoxWrapper.FillSignature(false,EForms.GetSignatureKeyData(eForm.ListEFormFields),eFormField.ValueString.Substring(1));
				trialContext.Say(eFormField.ValueLabel,signatureBoxWrapper.IsValid && !signatureBoxWrapper.SigIsBlank ? "valid" : "invalid");
			}
		}

		///<summary>For Read: the window with the eForm as it is now.</summary>
		private static void OpenEForm(TrialContext trialContext) {
			FrmEFormFillEdit frmEFormFillEdit=new FrmEFormFillEdit { EFormCur=EForms.GetEForm(trialContext.Keys["eform"]),Width=1000,Height=700 };
			Press(frmEFormFillEdit,"FrmEFormFillEdit_Load");
			trialContext.Kept["window"]=frmEFormFillEdit;
		}

		private static void InOpenEForm(TrialContext trialContext) {
			FrmEFormFillEdit frmEFormFillEdit=(FrmEFormFillEdit)trialContext.Kept["window"];
			SetAnswer(frmEFormFillEdit,"Notes","Mine");
			Press(frmEFormFillEdit,"butSave_Click");
			trialContext.Say("Saved",frmEFormFillEdit.IsDialogOK);
			SayEForm(trialContext);
		}

		private static void SaveEForm(TrialContext trialContext,string answer) {
			InEForm(trialContext,EForms.GetEForm(trialContext.Keys["eform"]),frm => {
				SetAnswer(frm,"Notes",answer);
				Press(frm,"butSave_Click");
			});
		}

		private static void SetAnswer(object frm,string label,string answer) {
			EFormField eFormField=((FrmEFormFillEdit)frm).EFormCur.ListEFormFields.Single(x => x.ValueLabel.Contains(label));
			SetTextOf(FindIn<WpfControls.UI.TextBox>((System.Windows.DependencyObject)eFormField.TagOD),answer);
		}

		private static void SignEForm(object frm) {
			Sign(Get<CtrlEFormFill>(frm,"ctrlEFormFill").GetSignatureBoxes().First().signatureBoxWrapper);
		}
		#endregion Windows
	}
}
