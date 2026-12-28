// The Images area: screenings, chart letters, the EOBs of payments and pre-authorizations, and the area's checks of Database Maintenance (docs/specs/api-images-forms.md; port note
// MA-ROUTE-FORMS).
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Text;
using System.Windows.Forms;
using OpenPmsDental;
using OpenPmsDental.UI;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api.ImagesArea;
using UnitTestsCore;
using static ApiTrialTests.Actions.ImagesWindows;
using static ApiTrialTests.WindowParts;

namespace ApiTrialTests.Actions {
	public static class ImagesScreensActions {
		private const EnumPermType CREATE_LETTER=EnumPermType.ProcComplCreate;
		private const EnumPermType EDIT_LETTER=EnumPermType.ProcCompleteNote;
		///<summary>A new sheet asks for no permission, nor does what a screening makes of it.</summary>
		private static readonly string[] _arrayOperationsScreening=new[] { "saveSheet","saveScreenFromSheet","saveScreenGroup" };

		public static readonly TrialAction[] Actions=new[] {
			#region Screenings
			new TrialAction("A new screening group is saved",ArrangePatients,x => InGroup(x,NewGroup(),form => {
				Type(form,"textDescription","Second grade");
				Press(form,"butSave_Click");
			})),
			new TrialAction("A new screening group is given up",ArrangePatients,x => InGroup(x,NewGroup(),form => Type(form,"textDescription","Not wanted"))) { ChangesNothing="Cancel is pressed" },
			new TrialAction("A child is added to a screening group",ArrangeGroup,x => {
				OnFrm(x,nameof(FrmPatientSelect),frm => {
					((FrmPatientSelect)frm).PatNumSelected=x.Keys["third"];
					((FrmPatientSelect)frm).IsDialogOK=true;
				});
				InGroup(x,GetGroup(x),form => {
					Press(form,"butAddPat_Click");
					Press(form,"butSave_Click");
				});
			}),
			new TrialAction("A child is taken off a screening group, the other refuses",ArrangeGroup,x => InGroup(x,GetGroup(x),form => {
				SelectRow(form,"gridScreenPats",0);
				Get<List<ScreenPat>>(form,"_listScreenPats")[1].PatScreenPerm=PatScreenPerm.Refused;//as the menu does
				Press(form,"butRemovePat_Click");
				Press(form,"butSave_Click");
			})),
			new TrialAction("The place and the text of a screening group are changed",ArrangeGroup,x => InGroup(x,GetGroup(x),form => {
				Type(form,"textDescription","Third grade, room 12");
				Type(form,"textScreenDate",DateTime.Today.AddDays(-2).ToShortDateString());
				Get<OpenPmsDental.UI.ComboBox>(form,"comboPlaceService").SelectedIndex=(int)PlaceOfService.School;
				Press(form,"butSave_Click");
			})),
			new TrialAction("A screening group is deleted with its screenings",ArrangeScreen,x => InGroup(x,GetGroup(x),form => Press(form,"butDelete_Click"))),
			new TrialAction("Two children without a name are screened",ArrangeGroup,x => {
				int countScreened=0;
				x.Windows[nameof(FormScreenEdit)]=form => {
					if(countScreened++==2) {
						return;//Cancel ends the round
					}
					Type(form,"textAge",(6+countScreened).ToString());
					Type(form,"textComments","Sealants needed");
					Get<OpenPmsDental.UI.CheckBox>(form,"checkNeedsSealants").CheckState=CheckState.Checked;
					Press(form,"butSave_Click");
				};
				InGroup(x,GetGroup(x),form => {
					Press(form,"butAddAnonymous_Click");
					Press(form,"butSave_Click");
				});
			}),
			new TrialAction("The children of a group are screened",ArrangeGroup,x => {
				x.Windows[nameof(FormScreenEdit)]=form => {
					Type(form,"textComments","Good");
					Press(form,"butSave_Click");
				};
				InGroup(x,GetGroup(x),form => {
					Press(form,"butStartScreens_Click");
					Press(form,"butSave_Click");
				});
			}),
			new TrialAction("A screening is changed",ArrangeScreen,x => InScreen(x,form => {
				Type(form,"textAge","9");
				Type(form,"textComments","Seen again");
				Get<OpenPmsDental.UI.CheckBox>(form,"checkHasCaries").CheckState=CheckState.Checked;
				Press(form,"butSave_Click");
			})),
			new TrialAction("A screening is deleted",ArrangeScreen,x => InScreen(x,form => Press(form,"butDelete_Click"))),
			new TrialAction("A screening that somebody else changed is saved",ArrangeScreen,x => EditScreen(x,(OpenPmsDentalBusiness.Screen)x.Kept["screen"],form => {
				Type(form,"textComments","Mine");
				Press(form,"butSave_Click");
			})) { Read=x => x.Kept["screen"]=Screens.GetOne(x.Keys["screen"]),Between=x => {
				OpenPmsDentalBusiness.Screen screen=Screens.GetOne(x.Keys["screen"]);
				screen.HasCaries=YN.Yes;
				Screens.Update(screen);
			} },
			new TrialAction("An old screening is opened and saved",x => {
				//One row stands for two kinds, and the save of the first has taken the zeros away.
				DataCore.NonQ("UPDATE screen SET Birthdate='0000-00-00' WHERE Birthdate<'1880-01-01' AND ScreenNum="+POut.Long(x.Keys["screen"]));
			},x => EditScreen(x,Screens.GetOne(x.Keys["screen"]),form => Press(form,"butSave_Click"))) { KindsOf="screen" },
			new TrialAction("The comment of an old screening is changed",x => { },x => EditScreen(x,Screens.GetOne(x.Keys["screen"]),form => {
				Type(form,"textComments","Seen again "+x.Kind);//two kinds can be one row
				Press(form,"butSave_Click");
			})) { KindsOf="screen" },
			new TrialAction("The children of a group are screened with sheets",x => {
				ArrangeGroup(x);
				Prefs.UpdateBool(PrefName.ScreeningsUseSheets,true);
			},x => {
				x.Windows[nameof(FormSheetFillEdit)]=form => Press(form,"butOK_Click");
				InGroup(x,GetGroup(x),form => {
					Press(form,"butStartScreens_Click");
					Press(form,"butSave_Click");
				});
			}) { OpenToAnybody=_arrayOperationsScreening },
			new TrialAction("A child without a name is screened with a sheet",x => {
				ArrangeGroup(x);
				Prefs.UpdateBool(PrefName.ScreeningsUseSheets,true);
			},x => {
				int countScreened=0;
				x.Windows[nameof(FormSheetFillEdit)]=form => {
					if(countScreened++==0) {
						Press(form,"butOK_Click");
					}
				};
				InGroup(x,GetGroup(x),form => {
					Press(form,"butAddAnonymous_Click");
					Press(form,"butSave_Click");
				});
			}) { OpenToAnybody=_arrayOperationsScreening },
			new TrialAction("The sheet of a screening is opened again and saved",x => {
				ArrangeScreeningSheet(x);
				Prefs.UpdateBool(PrefName.ScreeningsUseSheets,true);
			},x => {
				x.Windows[nameof(FormSheetFillEdit)]=form => {
					Answer(form,"Seen again",Get<Sheet>(form,"SheetCur").SheetFields.Single(y => y.FieldName=="Comments").YPos);
					Press(form,"butOK_Click");
				};
				InGroup(x,GetGroup(x),form => {
					SelectRow(form,"gridMain",0);
					Press(form,"gridMain_CellDoubleClick",form,new ODGridClickEventArgs(0,0,MouseButtons.Left));
					Press(form,"butSave_Click");
				});
			}) { Permission=EnumPermType.SheetEdit,DaysAgo=1,OpenToAnybody=new[] { "saveScreenGroup" } },
			#endregion Screenings

			#region Chart letters
			new TrialAction("A chart letter is made",ArrangePatients,x => CreateLetter(x,Bytes("Dear Robin"))) { Permission=CREATE_LETTER },
			new TrialAction("A chart letter without content is refused",ArrangePatients,x => CreateLetter(x,new byte[0])) { Permission=CREATE_LETTER },
			new TrialAction("The word processor saves a chart letter",ArrangeLetter,x => SaveVersion(x,"Dear Robin, again")) { Permission=EDIT_LETTER,DaysAgo=1 },
			new TrialAction("The word processor saves a chart letter that did not change",ArrangeLetter,x => SaveVersion(x,"Dear Robin")) { Permission=EDIT_LETTER,DaysAgo=1,ChangesNothing="a version is made only of other words" },
			new TrialAction("The word processor saves a chart letter that somebody deleted",ArrangeLetter,x => {
				ChartLetters.SaveNewVersion((Document)x.Kept["letter"],GetPatient(x),Bytes("Dear Robin, again"),Security.CurUser.UserNum,GetFolder(GetPatient(x)));
			}) { Permission=EDIT_LETTER,DaysAgo=1,Read=x => x.Kept["letter"]=GetLetter(x),Between=x => ChartLetters.Delete(GetLetter(x),Security.CurUser.UserNum),ChangesNothing="the letter is gone, and staff are told" },
			new TrialAction("The description and the date of a chart letter are changed",ArrangeLetter,x => InLetter(x,frm => {
				SetText(frm,"textDescript","Letter to the coach");
				SetText(frm,"textDate",DateTime.Today.AddDays(-2).ToShortDateString());
				Press(frm,"butSave_Click");
			})) { Permission=EDIT_LETTER,DaysAgo=1 },
			new TrialAction("A chart letter is signed",ArrangeLetter,x => {
				InLetter(x,frm => {
					Sign(GetSignatureBox(frm));
					Press(frm,"butSave_Click");
				});
				SayLetterSignature(x,x.Keys["letter"]);
			}) { Permission=EDIT_LETTER,DaysAgo=1 },
			new TrialAction("The signature of a chart letter is cleared",ArrangeSignedLetter,x => InLetter(x,frm => {
				GetSignatureBox(frm).ClearSignature();
				Press(frm,"butSave_Click");
			})) { Permission=EDIT_LETTER,DaysAgo=1 },
			new TrialAction("The description of a signed chart letter is changed",ArrangeSignedLetter,x => {
				InLetter(x,frm => {
					SetText(frm,"textDescript","Letter to the coach");
					Press(frm,"butSave_Click");
				});
				SayLetterSignature(x,x.Keys["letter"]);
			}) { Permission=EDIT_LETTER,DaysAgo=1 },
			new TrialAction("The word processor saves a signed chart letter",ArrangeSignedLetter,x => SaveVersion(x,"Dear Robin, again")) { Permission=EDIT_LETTER,DaysAgo=1 },
			new TrialAction("The description of a chart letter that somebody else changed is saved",ArrangeLetter,x => {
				OnFrm(x,nameof(FrmChartLetterProperties),frm => {
					SetText(frm,"textDescript","Mine");
					Press(frm,"butSave_Click");
				});
				new FrmChartLetterProperties((Document)x.Kept["letter"],GetPatient(x)).ShowDialog();
			}) { Permission=EDIT_LETTER,DaysAgo=1,Read=x => x.Kept["letter"]=GetLetter(x),Between=x => {
				Document document=GetLetter(x);
				Document documentOld=document.Copy();
				document.Description="Theirs";
				document.ProvNum=0;
				Documents.Update(document,documentOld);
			} },
			new TrialAction("A chart letter is deleted",ArrangeLetter,x => x.Say("Deleted",ChartLetterL.Delete(GetLetter(x)))) { Permission=EDIT_LETTER,DaysAgo=1 },
			new TrialAction("A chart letter was changed outside the program",x => {
				ArrangeLetter(x);
				File.WriteAllBytes(StoredFiles.GetPath(GetFolder(GetPatient(x)),GetLetter(x)),Bytes("Somebody else's words"));
			},x => InLetter(x,frm => Press(frm,"butSave_Click"))) { Permission=EDIT_LETTER,DaysAgo=1 },
			new TrialAction("An edit of a chart letter that was never stored is recovered",ArrangeLetter,Recover) { Permission=EDIT_LETTER,DaysAgo=1 },
			new TrialAction("An edit of a chart letter that was never stored is recovered beside a newer version",x => {
				ArrangeLetter(x);
				ChartLetters.SaveNewVersion(GetLetter(x),GetPatient(x),Bytes("Dear Robin, by somebody else"),Security.CurUser.UserNum,GetFolder(GetPatient(x)));
			},Recover) { Permission=EDIT_LETTER,DaysAgo=1 },
			new TrialAction("The word processor saves a chart letter that is too old to change",x => {
				ArrangeLetter(x);
				DataCore.NonQ("UPDATE document SET DateCreated=DATE_SUB(DateCreated,INTERVAL 30 DAY) WHERE DocNum="+POut.Long(x.Keys["letter"]));
			},x => SaveVersion(x,"Dear Robin, again")) { User=TrialUser.LimitedInDays,ChangesNothing="the user may change letters of the last days only" },
			new TrialAction("A chart letter is copied to Imaging",ArrangeLetter,CopyToImaging) { Permission=EnumPermType.ImageCreate },
			#endregion Chart letters

			#region EOBs
			new TrialAction("The PDF of an EOB is attached to a payment",ArrangePayment,x => AttachEob(x,EobAmendmentFiles.AddEob(ImagesFiles.Pdf(x),EobAmendmentFiles.EnumMode.ClaimPayment,
				x.Keys["payment"],0))) { Permission=EnumPermType.InsPayEdit },
			new TrialAction("A scanned EOB is attached to a payment",ArrangePayment,x => {
				using Bitmap bitmap=ImagesFiles.Draw();
				AttachEob(x,EobAmendmentFiles.AddEob(bitmap,EobAmendmentFiles.EnumMode.ClaimPayment,x.Keys["payment"],0));
			}) { Permission=EnumPermType.InsPayEdit },
			new TrialAction("The PDF of an EOB is attached to a preauthorization",ArrangePreAuth,x => AttachEob(x,EobAmendmentFiles.AddEob(ImagesFiles.Pdf(x),EobAmendmentFiles.EnumMode.PreAuth,0,
				x.Keys["claim"]))) { Permission=EnumPermType.ImageCreate },
			new TrialAction("The EOB of a payment is deleted",ArrangePaymentEob,DeleteEob) { Permission=EnumPermType.InsPayEdit },
			new TrialAction("The EOB of a preauthorization is deleted",x => {
				ArrangePreAuth(x);
				ArrangeEob(x,0,x.Keys["claim"]);
				x.Kept["eob"]=EobAttaches.GetOne(x.Keys["eobattach"]);
			},DeleteEob) { User=TrialUser.Administrator,Permission=EnumPermType.ImageDelete,OpenToAnybody=new[] { "deleteEobAttach" },//IsAuthorizedToDeleteEob: none is asked for a preauthorization's
				ChangeBack=x => OpenPmsDentalBusiness.Crud.EobAttachCrud.Insert((EobAttach)x.Kept["eob"],true) },
			new TrialAction("The EOB of a payment is deleted while another program reads it",ArrangePaymentEob,x => {
				using FileStream fileStream=new FileStream(StoredFiles.GetPath(ImageStore.GetEobFolder(),EobAttaches.GetOne(x.Keys["eobattach"])),FileMode.Open,FileAccess.Read,FileShare.Read);
				DeleteEob(x);
			}) { Permission=EnumPermType.InsPayEdit },
			new TrialAction("An old EOB is deleted",x => { },DeleteEob) { KindsOf="eobattach",User=TrialUser.Administrator,Permission=EnumPermType.InsPayEdit },
			#endregion EOBs

			#region Database Maintenance: they put right what other actions need wrong, so they are the last
			Check(nameof(DatabaseMaintenances.DocumentWithInvalidDate),x => DataCore.NonQ("UPDATE document SET DateCreated='0001-01-01' WHERE DocNum="+POut.Long(x.Keys["document"])),
				DatabaseMaintenances.DocumentWithInvalidDate),
			Check(nameof(DatabaseMaintenances.DocumentWithNoCategory),x => DataCore.NonQ("UPDATE document SET DocCategory=0 WHERE DocNum="+POut.Long(x.Keys["document"])),
				DatabaseMaintenances.DocumentWithNoCategory),
			Check(nameof(DatabaseMaintenances.SheetDepositSlips),x => NewSheet(0,SheetTypeEnum.DepositSlip),DatabaseMaintenances.SheetDepositSlips),
			Check(nameof(DatabaseMaintenances.SheetFieldsWithEmptyItemColor),x => {
				//The window counts them, and only the direct side has the box of a referral letter that is a PDF (FORMS 12).
				DataCore.NonQ("DELETE sheetfield FROM sheetfield INNER JOIN sheet ON sheet.SheetNum=sheetfield.SheetNum WHERE sheet.SheetType="+POut.Int((int)SheetTypeEnum.ReferralLetter)
					+" AND sheetfield.FieldType="+POut.Int((int)SheetFieldType.SigBox));
				DataCore.NonQ("UPDATE sheetfield SET ItemColor=0 WHERE SheetNum="+POut.Long(NewSheet(x.Keys["patient"])));
			},DatabaseMaintenances.SheetFieldsWithEmptyItemColor),
			Check(nameof(DatabaseMaintenances.SheetsWithNoSheetFields),x => {
				long sheetNum=NewSheet(x.Keys["patient"]);
				DataCore.NonQ("UPDATE sheet SET IsWebForm=1 WHERE SheetNum="+POut.Long(sheetNum));
				DataCore.NonQ("DELETE FROM sheetfield WHERE SheetNum="+POut.Long(sheetNum));
			},DatabaseMaintenances.SheetsWithNoSheetFields),
			Check("CreateDocumentsFromBase64Notes",x => {
				DataCore.NonQ("UPDATE document SET Note='"+DatabaseMaintenances.DOCUMENT_NOTE_PREFIX_BASE64+"png_"+Convert.ToBase64String(ImagesFiles.PictureBytes(40,30))
					+"' WHERE DocNum="+POut.Long(x.Keys["document"]));
			},(verbose,dbmMode) => ImagesMaintenance.IsCheckRouted(dbmMode) ? ImagesMaintenance.RunCheck("CreateDocumentsFromBase64Notes",verbose)
				: DatabaseMaintenances.CreateDocumentsFromBase64Notes().GetLog()),//as FormDatabaseMaintenance.Base64DocumentsFix
			#endregion Database Maintenance
		};

		public static readonly TrialRace[] Races=new[] {
			new TrialRace("Two people save one screening group",ArrangeGroup,x => InGroup(x,GetGroup(x),form => {
				Type(form,"textDescription","Third grade");
				Press(form,"butSave_Click");
			}),x => InGroup(x,GetGroup(x),form => {
				SelectRow(form,"gridScreenPats",0);
				Press(form,"butRemovePat_Click");
				Type(form,"textDescription","Fourth grade");//the window saves the description that it opened with, changed or not, on both sides; of two that are typed, the last one stays
				Press(form,"butSave_Click");
			}),x => {
				x.Say("The group",GetGroup(x).Description);
				x.Say("Children",ScreenPats.GetForScreenGroup(x.Keys["group"]).Count);
			}),
			new TrialRace("Two word processors save one chart letter",ArrangeLetter,x => SaveVersion(x,"One"),x => SaveVersion(x,"Two"),x => {
				List<Document> listDocuments=Documents.GetAllWithPat(x.Keys["patient"]).ToList();
				x.Say("Versions",listDocuments.Count);
				x.Say("Current ones",listDocuments.Count(y => ChartLetters.GetStatus(y)==EnumChartLetterStatus.Current));
			}) { Permission=EDIT_LETTER },
		};

		#region Screening
		private static void ArrangePatients(TrialContext trialContext) {
			Prefs.UpdateBool(PrefName.ScreeningsUseSheets,false);
			Patient patient=Rows.NewPatient();
			trialContext.Keys["patient"]=patient.PatNum;
			trialContext.Keys["second"]=Rows.NewPatient(fName:"Kim",guarantor:patient.PatNum).PatNum;
			trialContext.Keys["third"]=Rows.NewPatient(fName:"Sam",guarantor:patient.PatNum).PatNum;
		}

		private static Patient GetPatient(TrialContext trialContext) {
			return Patients.GetPat(trialContext.Keys["patient"]);
		}

		private static ScreenGroup NewGroup() {
			return new ScreenGroup { SGDate=DateTime.Today.AddDays(-1),Description="First grade",ProvName="Example Screener",County="",GradeSchool="",IsNew=true };
		}

		///<summary>With two children who may be screened.</summary>
		private static void ArrangeGroup(TrialContext trialContext) {
			ArrangePatients(trialContext);
			trialContext.Keys["group"]=ScreenGroups.Insert(NewGroup());
			foreach(string key in new[] { "patient","second" }) {
				trialContext.Keys["screenpat-"+key]=ScreenPats.Insert(new ScreenPat { PatNum=trialContext.Keys[key],ScreenGroupNum=trialContext.Keys["group"],PatScreenPerm=PatScreenPerm.Allowed });
			}
		}

		private static void ArrangeScreen(TrialContext trialContext) {
			ArrangeGroup(trialContext);
			trialContext.Keys["screen"]=Screens.Insert(new OpenPmsDentalBusiness.Screen { ScreenGroupNum=trialContext.Keys["group"],ScreenGroupOrder=1,ScreenPatNum=trialContext.Keys["screenpat-patient"],
				Age=8,Comments="First visit",Birthdate=DateTime.Today.AddYears(-8) });
		}

		private static void ArrangeScreeningSheet(TrialContext trialContext) {
			ArrangeGroup(trialContext);
			Sheet sheet=SheetUtil.CreateSheet(SheetsInternal.GetSheetDef(SheetInternalType.Screening));
			sheet.IsNew=true;
			sheet.PatNum=trialContext.Keys["patient"];
			sheet.DateTimeSheet=DateTime.Today.AddDays(-1).AddHours(9);
			SheetParameter.SetParameter(sheet,"ScreenGroupNum",trialContext.Keys["group"]);
			SheetParameter.SetParameter(sheet,"PatNum",trialContext.Keys["patient"]);
			SheetFiller.FillFields(sheet);
			Sheets.SaveNewSheet(sheet);
			trialContext.Keys["screen"]=Screens.CreateScreenFromSheet(sheet,new OpenPmsDentalBusiness.Screen { ScreenGroupNum=trialContext.Keys["group"],ScreenGroupOrder=1,
				ScreenPatNum=trialContext.Keys["screenpat-patient"] }).ScreenNum;
		}

		private static ScreenGroup GetGroup(TrialContext trialContext) {
			return ScreenGroups.GetScreenGroup(trialContext.Keys["group"]);
		}

		private static void InGroup(TrialContext trialContext,ScreenGroup screenGroup,Action<Form> action) {
			trialContext.Windows[nameof(FormScreenGroupEdit)]=action;
			using FormScreenGroupEdit formScreenGroupEdit=new FormScreenGroupEdit(screenGroup);
			trialContext.Say("Closed with",formScreenGroupEdit.ShowDialog());
		}

		///<summary>As the group's window opens it.</summary>
		private static void InScreen(TrialContext trialContext,Action<Form> action) {
			trialContext.Windows[nameof(FormScreenEdit)]=action;
			InGroup(trialContext,GetGroup(trialContext),form => Press(form,"gridMain_CellDoubleClick",form,new ODGridClickEventArgs(0,0,MouseButtons.Left)));
		}

		///<summary>Without the group's window, for a screening that was read earlier and for an old one, whose group may be gone.</summary>
		private static void EditScreen(TrialContext trialContext,OpenPmsDentalBusiness.Screen screen,Action<Form> action) {
			trialContext.Windows[nameof(FormScreenEdit)]=action;
			using FormScreenEdit formScreenEdit=new FormScreenEdit { ScreenCur=screen,ScreenGroupCur=ScreenGroups.GetScreenGroup(screen.ScreenGroupNum)
				??new ScreenGroup { ScreenGroupNum=screen.ScreenGroupNum } };
			trialContext.Say("Closed with",formScreenEdit.ShowDialog());
		}
		#endregion Screening

		#region Letters
		private static byte[] Bytes(string text) {
			return Encoding.ASCII.GetBytes(text);
		}

		private static string GetFolder(Patient patient) {
			return ImageStore.GetPatientFolder(patient,ImageStore.GetPreferredAtoZpath());
		}

		///<summary>After the merge, as the Chart does.</summary>
		private static void CreateLetter(TrialContext trialContext,byte[] arrayBytes) {
			Patient patient=GetPatient(trialContext);
			trialContext.SayKey("The letter","document",ChartLetters.CreateLetter(patient,arrayBytes,".docx","Letter to the school",patient.PriProv,Security.CurUser.UserNum,DateTime.Now,
				GetFolder(patient)).DocNum);
		}

		private static void ArrangeLetter(TrialContext trialContext) {
			ArrangePatients(trialContext);
			Patient patient=GetPatient(trialContext);
			trialContext.Keys["letter"]=ChartLetters.CreateLetter(patient,Bytes("Dear Robin"),".docx","Letter to the school",patient.PriProv,Security.CurUser.UserNum,
				DateTime.Today.AddDays(-1).AddHours(9),GetFolder(patient)).DocNum;
		}

		private static void ArrangeSignedLetter(TrialContext trialContext) {
			ArrangeLetter(trialContext);
			Document document=GetLetter(trialContext);
			Document documentOld=document.Copy();
			using SignatureBoxWrapper signatureBoxWrapper=new SignatureBoxWrapper { SignatureMode=SignatureBoxWrapper.SigMode.Document };
			Sign(signatureBoxWrapper);
			document.Signature=signatureBoxWrapper.GetSignature(ChartLetters.GetSignatureKeyData(Bytes("Dear Robin")));
			ChartLetters.UpdateProperties(document,documentOld,Security.CurUser.UserNum);
		}

		private static Document GetLetter(TrialContext trialContext) {
			return Documents.GetByNum(trialContext.Keys["letter"]);
		}

		private static SignatureBoxWrapper GetSignatureBox(object frm) {
			return Get<SignatureBoxWrapper>(frm,"signatureBoxWrapper");
		}

		///<summary>What the properties would show when they are opened again.</summary>
		private static void SayLetterSignature(TrialContext trialContext,long docNum) {
			Document document=Documents.GetByNum(docNum);
			if(document.Signature=="") {
				trialContext.Say("The signature","none");
				return;
			}
			using SignatureBoxWrapper signatureBoxWrapper=new SignatureBoxWrapper { SignatureMode=SignatureBoxWrapper.SigMode.Document };
			signatureBoxWrapper.FillSignature(document.SigIsTopaz,ChartLetters.GetSignatureKeyData(ChartLetters.GetFileBytes(document,GetFolder(GetPatient(trialContext)))),document.Signature);
			trialContext.Say("The signature",signatureBoxWrapper.IsValid && !signatureBoxWrapper.SigIsBlank ? "valid" : "invalid");
		}

		private static void InLetter(TrialContext trialContext,Action<object> action) {
			OnFrm(trialContext,nameof(FrmChartLetterProperties),action);
			trialContext.Say("Saved",ChartLetterL.ShowProperties(GetLetter(trialContext),GetPatient(trialContext)));
		}

		private static void SaveVersion(TrialContext trialContext,string text) {
			Document? document=ChartLetters.SaveNewVersion(GetLetter(trialContext),GetPatient(trialContext),Bytes(text),Security.CurUser.UserNum,GetFolder(GetPatient(trialContext)));
			if(document==null) {
				trialContext.Say("Another version","none");
				return;
			}
			trialContext.SayKey("Another version","document",document.DocNum);
			trialContext.Say("Signed",document.Signature!="");
		}

		///<summary>The working copy that a program left behind.</summary>
		private static void Recover(TrialContext trialContext) {
			string path=Path.Combine(trialContext.Folder,"Letter to the school.docx");
			File.WriteAllBytes(path,Bytes("Dear Robin, never stored"));
			Document document=ChartLetters.RecoverOrphanedEdit(new ChartLetterOrphanedEdit { PatNum=trialContext.Keys["patient"],BaseDocNum=trialContext.Keys["letter"],FolderPath=trialContext.Folder,
				WorkingFilePath=path,BaseHash=ChartLetters.ComputeHash(Bytes("Dear Robin")),UserNum=Security.CurUser.UserNum },GetPatient(trialContext),Security.CurUser.UserNum,
				GetFolder(GetPatient(trialContext)));
			trialContext.SayKey("The letter","document",document.DocNum);
		}
		#endregion Letters

		#region EOBs
		private static void ArrangePayment(TrialContext trialContext) {
			trialContext.Keys["payment"]=ClaimPaymentT.CreateClaimPayment(DateTime.Today.AddDays(-1),120,"1001","","","Example Dental Plan",DateTime.Today.AddDays(-1),0,0,1).ClaimPaymentNum;
		}

		private static void ArrangePaymentEob(TrialContext trialContext) {
			ArrangePayment(trialContext);
			ArrangeEob(trialContext,trialContext.Keys["payment"],0);
		}

		private static void ArrangePreAuth(TrialContext trialContext) {
			ArrangePatients(trialContext);
			trialContext.Keys["claim"]=Claims.Insert(new Claim { PatNum=trialContext.Keys["patient"],ClaimType="PreAuth",ClaimStatus="S",DateSent=DateTime.Today.AddDays(-1),
				DateService=DateTime.Today.AddDays(-1) });
		}

		private static void ArrangeEob(TrialContext trialContext,long claimPaymentNum,long claimNumPreAuth) {
			using Bitmap bitmap=ImagesFiles.Draw(80,60);
			trialContext.Keys["eobattach"]=ImageStore.ImportEobAttach(bitmap,claimPaymentNum,claimNumPreAuth).EobAttachNum;
		}

		private static void AttachEob(TrialContext trialContext,EobAttach eobAttach) {
			trialContext.SayKey("The EOB","eobattach",eobAttach.EobAttachNum);
		}

		///<summary>As the program does on a computer without a word processor, which could make a PDF of it: the letter's own file is the copy.</summary>
		private static void CopyToImaging(TrialContext trialContext) {
			Document letter=GetLetter(trialContext);
			Patient patient=GetPatient(trialContext);
			string path=Path.Combine(trialContext.Folder,"Letter"+Path.GetExtension(letter.FileName));
			File.WriteAllBytes(path,ChartLetters.GetFileBytes(letter,GetFolder(patient)));
			trialContext.SayKey("The copy","document",ImageStore.Import(path,ImagesActions.CATEGORY,patient,actionFields:x => {
				x.Description=ChartLetters.GetProgNoteDescription(letter.Description,(byte)EnumChartLetterStatus.Current);
				x.ProvNum=letter.ProvNum;
			}).DocNum);
		}

		///<summary>As the toolbar of the EOB window.</summary>
		private static void DeleteEob(TrialContext trialContext) {
			EobAmendmentFiles.FileEntry fileEntry=EobAmendmentFiles.GetFileEntry(EobAttaches.GetOne(trialContext.Keys["eobattach"]));
			if(EobAmendmentFiles.IsAuthorizedToDeleteEob(fileEntry)) {
				trialContext.Say("Deleted",SetupListsL.TrySave(() => EobAmendmentFiles.DeleteEob(fileEntry)));
			}
		}
		#endregion EOBs

		private static TrialAction Check(string check,Action<TrialContext> arrange,Func<bool,DbmMode,string> funcFix) {
			return new TrialAction("Database Maintenance fixes "+check,x => {
				ArrangePatients(x);
				using Bitmap bitmap=ImagesFiles.Draw(80,60);
				x.Keys["document"]=ImageStore.Import(bitmap,ImagesActions.CATEGORY,ImageType.Photo,GetPatient(x)).DocNum;
				arrange(x);
			},x => x.Say("The window's text",funcFix(true,DbmMode.Fix))) { User=TrialUser.Administrator,Permission=EnumPermType.Setup };
		}
	}
}
