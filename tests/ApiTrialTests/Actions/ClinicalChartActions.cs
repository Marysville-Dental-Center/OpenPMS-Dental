// The chart, as staff work with it: prescriptions and what an e-prescribing service answers, the marks and drawings of the tooth chart, orthodontic hardware, the orthodontic chart and its columns,
// and periodontal exams. No e-prescribing service is called: its answers are made up here.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Reflection;
using System.Windows.Forms;
using OpenPmsDental;
using OpenPmsDental.UI;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api.Clinical;
using UnitTestsCore;
using static ApiTrialTests.Actions.ClinicalRows;
using static ApiTrialTests.Actions.ClinicalWindows;
using static ApiTrialTests.WindowParts;

namespace ApiTrialTests.Actions {
	public static class ClinicalChartActions {
		///<summary>As NewCrop numbers a prescription.</summary>
		private const string NEWCROP_GUID="ba4d4a84-af0a-4cbf-9437-36feda97d1b6";
		///<summary>The staff's number at DoseSpot.</summary>
		private const int PRESCRIBER=70;

		///<summary>The window takes the chart and gives it back whoever has it open. A save sent again changes nothing, and only a change asks for the permission by the visit's date: that a user with
		///fewer days is refused, the run as this user shows.</summary>
		private static readonly string[] _arrayOperationsOfOrthoChart=new[] { "startOrthoChartDay","setOrthoChartLock","saveOrthoChart" };

		public static readonly TrialAction[] Actions=new[] {
			#region Prescriptions
			new TrialAction("A prescription is written from a template",ArrangeRx,x => InRxSelect(x,form => {
				Answer(x,nameof(FormRxEdit),y => Press(y,"butSave_Click"));
				Select<RxDef>(x,form,"gridMain",y => y.RxDefNum==x.Keys["template"]);
				Press(form,"butOK_Click");
			})),
			new TrialAction("A prescription is written from a template with a medication code",x => {
				StartEhr(x);
				AddRx(x);
				AddRxNorm("723","Trial amoxicillin");
				DataCore.NonQ("UPDATE rxdef SET RxCui=723 WHERE RxDefNum="+POut.Long(x.Keys["template"]));
			},x => InRxSelect(x,form => {
				Answer(x,nameof(FormRxEdit),y => Press(y,"butSave_Click"));
				Select<RxDef>(x,form,"gridMain",y => y.RxDefNum==x.Keys["template"]);
				Press(form,"butOK_Click");
			})),
			new TrialAction("A prescription is written, with the line of the chart",ArrangeRx,x => {//ControlChart.Tool_Rx_Click
				InRxSelect(x,form => {
					Answer(x,nameof(FormRxEdit),y => Press(y,"butSave_Click"));
					Select<RxDef>(x,form,"gridMain",y => y.RxDefNum==x.Keys["template"]);
					Press(form,"butOK_Click");
				});
				RxPats.LogCreated(x.Keys["patient"]);
			}),
			new TrialAction("A prescription is written by hand",ArrangeRx,x => InRxSelect(x,form => {
				Answer(x,nameof(FormRxEdit),y => {
					Type(y,"textDrug","Trial ibuprofen 600 mg");
					Type(y,"textSig","One every 8 hours");
					Type(y,"textDisp","20");
					Type(y,"textRefills","1");
					Type(y,"textNotes","After the extraction");
					Type(y,"textPatInstructions","Take it with food");
					Press(y,"butSave_Click");
				});
				Press(form,"butBlank_Click");
			})),
			new TrialAction("A prescription gets other directions",ArrangeRx,x => EditRx(x,"rx",form => {
				Type(form,"textSig","Two at once, then one every 8 hours");
				Type(form,"textRefills","2");
				Press(form,"butSave_Click");
			})),
			new TrialAction("The status of a prescription is changed",ArrangeRx,x => EditRx(x,"rx",form => {
				Get<OpenPmsDental.UI.ComboBox>(form,"comboSendStatus").SelectedIndex=(int)RxSendStatus.CalledIn;
				Press(form,"butSave_Click");
			})),
			new TrialAction("A prescription is saved without a change",ArrangeRx,x => EditRx(x,"rx",form => Press(form,"butSave_Click"))) { ChangesNothing="nothing was changed in the window" },
			new TrialAction("A prescription is deleted",ArrangeRx,x => EditRx(x,"rx",form => Press(form,"butDelete_Click"))),
			new TrialAction("A prescription somebody else changed meanwhile is saved",ArrangeRx,x => EditRx(x,"rx",form => {
				DataCore.NonQ("UPDATE rxpat SET Sig='One each evening' WHERE RxNum="+POut.Long(x.Keys["rx"]));
				Type(form,"textDisp","30");
				Press(form,"butSave_Click");
			})),
			new TrialAction("An old prescription gets a note",Start,x => EditRx(x,"rxpat",form => {
				TypeMore(form,"textNotes","asked for by telephone");
				Press(form,"butSave_Click");
			})) { KindsOf="rxpat" },
			new TrialAction("A prescription is printed",ArrangeRx,x => PrintRxs("rx")(x)),
			new TrialAction("Three prescriptions are printed at once, one of them sent before",ArrangeRx,x => PrintRxs("rx","second rx","sent rx")(x)),
			new TrialAction("A report of the monitoring program is opened",ArrangeRx,x => RxPats.CreatePdmpAccessLog(GetPatient(x),Security.CurUser,Programs.GetCur(ProgramName.PDMP))),
			new TrialAction("A report of the other monitoring program is opened",ArrangeRx,
				x => RxPats.CreatePdmpAccessLog(GetPatient(x),Security.CurUser,Programs.GetCur(ProgramName.Bamboo))),
			#endregion Prescriptions

			#region Electronic prescribing
			new TrialAction("NewCrop is opened for a patient",ArrangeRx,x => OpenErx(x,ErxOption.NewCrop,"eRx entry made for provider")),
			new TrialAction("DoseSpot is opened for a patient",ArrangeRx,x => OpenErx(x,ErxOption.DoseSpot,"eRx DoseSpot entry made for provider")),
			new TrialAction("NewCrop answers with a new prescription",ArrangeErx,x => AnswerOfNewCrop(x,MakeNewCrop(x,NEWCROP_GUID,"One daily","Drink water"))),
			new TrialAction("NewCrop answers with a prescription it changed",ArrangeNewCropStored,x => AnswerOfNewCrop(x,MakeNewCrop(x,NEWCROP_GUID,"Two daily",""))),
			new TrialAction("NewCrop answers with the same prescription again",ArrangeNewCropStored,x => AnswerOfNewCrop(x,MakeNewCrop(x,NEWCROP_GUID,"One daily",""))) { ChangesNothing="the prescription is stored as it came" },
			new TrialAction("NewCrop no longer lists a prescription",ArrangeNewCropStored,
				x => AnswerOfNewCrop(x,MakeNewCrop(x,"0f3a6a52-3b1e-4bb0-9d0a-51f7c2d9e811","One daily",""))),
			new TrialAction("DoseSpot answers with prescriptions of every status",ArrangeErx,x => AnswerOfDoseSpot(x,
				MakeDoseSpot(1,DoseSpotREST.PrescriptionStatus.eRxSent),
				MakeDoseSpot(2,DoseSpotREST.PrescriptionStatus.FaxSent),
				MakeDoseSpot(3,DoseSpotREST.PrescriptionStatus.Printed),
				MakeDoseSpot(4,DoseSpotREST.PrescriptionStatus.Entered),
				MakeDoseSpot(5,DoseSpotREST.PrescriptionStatus.Error),
				MakeDoseSpot(6,DoseSpotREST.PrescriptionStatus.eRxSent,prescriberId:99))),
			new TrialAction("DoseSpot answers with what the patient takes",ArrangeErx,x => AnswerOfDoseSpot(x,
				new DoseSpotMedicationWrapper(null,new DoseSpotSelfReported { SelfReportedMedicationId=8,DisplayName="Trial vitamin",MedicationStatus=DoseSpotREST.MedicationStatus.Active,
					DateReported=DateTime.Today.AddDays(-3) }))),
			new TrialAction("DoseSpot answers with a prescription it deleted",ArrangeDoseSpotStored,x => AnswerOfDoseSpot(x,MakeDoseSpot(1,DoseSpotREST.PrescriptionStatus.Deleted))),
			new TrialAction("DoseSpot answers with a prescription that stopped",x => {
				Prefs.UpdateInt(PrefName.MedDefaultStopDays,0);//otherwise the medication has its last day already
				Prefs.RefreshCache();
				ArrangeDoseSpotStored(x);
			},x => AnswerOfDoseSpot(x,
				MakeDoseSpot(1,DoseSpotREST.PrescriptionStatus.eRxSent,medicationStatus:DoseSpotREST.MedicationStatus.Discontinued,dateInactive:DateTime.Today.AddDays(-1)))),
			new TrialAction("DoseSpot answers with the same prescription again",ArrangeDoseSpotStored,x => AnswerOfDoseSpot(x,MakeDoseSpot(1,DoseSpotREST.PrescriptionStatus.eRxSent))) { ChangesNothing="the prescription is stored as it came" },
			new TrialAction("The patient's number at DoseSpot is stored",x => {
				ArrangeRx(x);
				DoseSpot.GetDoseSpotRoot();
			},x => x.Say("Number",DoseSpot.CreateOIDForPatient(8844,x.Keys["patient"]).IDExternal)),
			new TrialAction("A second number at DoseSpot is stored for a patient",x => {
				ArrangeRx(x);
				OIDExternals.Insert(new OIDExternal { rootExternal=DoseSpot.GetDoseSpotRoot()+"."+POut.Int((int)IdentifierType.Patient),IDExternal="8811",IDInternal=x.Keys["patient"],
					IDType=IdentifierType.Patient });
			},x => x.Say("Number",DoseSpot.CreateOIDForPatient(8844,x.Keys["patient"]).IDExternal)),
			new TrialAction("A medication gets the number DoseSpot gave it",ArrangeMedications,x => StoreDoseSpotNumber(x,"medicationpat")),
			new TrialAction("A medication and its prescription get the number DoseSpot gave them",x => {
				ArrangeMedications(x);
				AddRx(x);
				string erxGuid=Erx.UnsentPrefix+x.Keys["medicationpat"];
				DataCore.NonQ("UPDATE medicationpat SET ErxGuid='"+POut.String(erxGuid)+"' WHERE MedicationPatNum="+POut.Long(x.Keys["medicationpat"]));
				DataCore.NonQ("UPDATE rxpat SET ErxGuid='"+POut.String(erxGuid)+"' WHERE RxNum="+POut.Long(x.Keys["rx"]));
			},x => StoreDoseSpotNumber(x,"medicationpat")),
			#endregion Electronic prescribing

			#region Tooth chart
			new TrialAction("Two teeth are marked missing",Start,x => InChart(x,form => Press(form,"butMissing_Click"),"1","16")),
			new TrialAction("A missing tooth is there after all",ArrangeTeeth,x => InChart(x,form => Press(form,"butNotMissing_Click"),"1")),
			new TrialAction("The patient has no teeth",ArrangeTeeth,x => InChart(x,form => Press(form,"butEdentulous_Click"))),
			new TrialAction("A tooth is hidden",ArrangeTeeth,x => InChart(x,form => Press(form,"butHidden_Click"),"17")),
			new TrialAction("A hidden tooth is shown again",ArrangeTeeth,x => InChart(x,form => {
				Get<OpenPmsDental.UI.ListBox>(form,"listHidden").SelectedIndex=0;
				Press(form,"butUnhide_Click");
			})),
			new TrialAction("A tooth is moved and turned",Start,x => InChart(x,form => {
				Type(form,"textShiftM","2");
				Type(form,"textRotate","-15");
				Press(form,"butApplyMovements_Click");
			},"8")),
			new TrialAction("A turned tooth is turned further",ArrangeTeeth,x => InChart(x,form => Press(form,"butRotatePlus_Click"),"9")),
			new TrialAction("All movements are cleared",ArrangeTeeth,x => InChart(x,form => Press(form,"butClearAllMovements_Click"))),
			new TrialAction("The movements of one tooth are cleared",ArrangeTeeth,x => InChart(x,form => Press(form,"butClearSelectedMovements_Click"),"9")),
			new TrialAction("All teeth are primary",Start,x => InChart(x,form => Press(form,"butAllPrimary_Click"))),
			new TrialAction("The teeth are mixed",Start,x => InChart(x,form => Press(form,"butMixed_Click"))),
			new TrialAction("One tooth is primary",Start,x => InChart(x,form => Press(form,"butPrimary_Click"),"4")),
			new TrialAction("All teeth are permanent",ArrangeTeeth,x => InChart(x,form => Press(form,"butAllPerm_Click"))),
			new TrialAction("A line is drawn on the tooth chart",Start,x => InChart(x,form => Draw(form,"radioPen","10,10;20,20;30,35"))),
			new TrialAction("A line on the tooth chart is erased",ArrangeTeeth,x => InChart(x,form => Draw(form,"radioEraser","50,50;60,60"))),
			new TrialAction("A line on the tooth chart gets another color",ArrangeTeeth,x => InChart(x,form => {
				Get<Panel>(form,"panelDrawColor").BackColor=Color.Red;
				Draw(form,"radioColorChanger","50,50;60,60");
			})),
			new TrialAction("A text is put on the tooth chart",Start,x => InChart(x,form => {
				Answer(x,nameof(InputBox),y => {
					InputText(y,"Check this one");
					Press(y,"butOK_Click");
				});
				Press(form,"butAddText_Click");
			})),
			new TrialAction("A text on the tooth chart is changed",ArrangeTeeth,x => InChart(x,form => {
				Answer(x,nameof(InputBox),y => {
					InputText(y,"Seen in March");
					Press(y,"butOK_Click");
				});
				Get<OpenPmsDental.UI.ListBox>(form,"listBoxText").SelectedIndex=0;
				Press(form,"listBoxText_DoubleClick");
			})),
			new TrialAction("A text on the tooth chart is deleted",ArrangeTeeth,x => InChart(x,form => {
				Get<OpenPmsDental.UI.ListBox>(form,"listBoxText").SelectedIndex=0;
				Press(form,"butDeleteText_Click");
			})),
			new TrialAction("An old mark on the tooth chart gets another color",Start,x => {
				ToothInitial toothInitial=OpenPmsDentalBusiness.Crud.ToothInitialCrud.SelectOne(x.Keys["toothinitial"]);
				ToothInitial toothInitialOld=toothInitial.Copy();
				if(toothInitial.InitialType!=ToothInitialType.Drawing) {
					x.Say("Kind",toothInitial.InitialType);
					return;
				}
				toothInitial.ColorDraw=toothInitial.ColorDraw.ToArgb()==Color.Blue.ToArgb() ? Color.Red : Color.Blue;//one row may stand for several kinds
				x.Say("Saved",ClinicalL.TrySave(() => ToothInitials.Update(toothInitial,toothInitialOld),toothInitial,toothInitialOld));
			}) { KindsOf="toothinitial",ChangesNothing="it is no drawing, and only a drawing gets another color" },
			#endregion Tooth chart

			#region Orthodontic hardware
			new TrialAction("Brackets, a wire and an elastic are charted",ArrangeHardware,x => InOrtho(x,form => {
				Answer(x,nameof(FormOrthoHardwareAdd),y => {
					Get<GridOD>(y,"gridMain").SetAll(true);
					Press(y,"butOK_Click");
				});
				Press(form,"butOrthoAdd_Click");
			},"6","7","8","25","26")),
			new TrialAction("The hardware of an earlier exam is copied to today",ArrangeHardware,x => InOrtho(x,form => Press(form,"butOrthoCopy_Click"))),
			new TrialAction("One bracket of an earlier exam is copied to today",ArrangeHardware,x => InOrtho(x,form => {
				Get<GridOD>(form,"gridOrtho").SetSelected(0,true);
				Press(form,"butOrthoCopy_Click");
			})),
			new TrialAction("Two brackets are hidden",ArrangeHardware,x => InOrtho(x,form => {
				Get<GridOD>(form,"gridOrtho").SetAll(true);
				Press(form,"butHideOrtho_Click");
			})),
			new TrialAction("A hidden bracket is shown again",x => {
				ArrangeHardware(x);
				DataCore.NonQ("UPDATE orthohardware SET IsHidden=1 WHERE PatNum="+POut.Long(x.Keys["patient"]));
			},x => InOrtho(x,form => {
				Check(form,"checkShowHidden",true);
				Get<GridOD>(form,"gridOrtho").SetSelected(0,true);
				Press(form,"butUnhideOrtho_Click");
			})),
			new TrialAction("Two brackets are deleted",ArrangeHardware,x => InOrtho(x,form => {
				Get<GridOD>(form,"gridOrtho").SetAll(true);
				Press(form,"butOrthoDelete_Click");
			})),
			new TrialAction("The hardware of a prescription is charted",ArrangeHardware,x => InOrtho(x,form => {
				Answer(x,nameof(FormOrthoRxSelect),y => {
					Get<OpenPmsDental.UI.ListBox>(y,"listBoxAvail").SetAll(true);
					Press(y,"butSelect_Click");
					Press(y,"butOK_Click");
				});
				Press(form,"butOrthoRx_Click");
			})),
			new TrialAction("A bracket gets a note",ArrangeHardware,x => EditHardware(x,form => {
				Type(form,"textNote","Bonded again");
				Press(form,"butSave_Click");
			})),
			new TrialAction("A bracket is deleted in its window",ArrangeHardware,x => EditHardware(x,form => Press(form,"butDelete_Click"))),
			new TrialAction("A kind of hardware is added",ArrangeHardware,x => InHardwareSpecs(x,form => {
				Answer(x,nameof(FormOrthoHardwareSpecEdit),y => {
					Type(y,"textDescription","Trial ceramic bracket");
					Press(y,"butSave_Click");
				});
				Press(form,"butAdd_Click");
			})) { User=TrialUser.Administrator },
			new TrialAction("A kind of hardware is hidden",ArrangeHardware,x => InHardwareSpecs(x,form => {
				Answer(x,nameof(FormOrthoHardwareSpecEdit),y => {
					Check(y,"checkHidden",true);
					Press(y,"butSave_Click");
				});
				Press(form,"gridMain_CellDoubleClick",form,At(0,1));
			})) { User=TrialUser.Administrator },
			new TrialAction("A kind of hardware that is used is deleted",ArrangeHardware,x => InHardwareSpecs(x,form => {
				Answer(x,nameof(FormOrthoHardwareSpecEdit),y => Press(y,"butDelete_Click"));
				Press(form,"gridMain_CellDoubleClick",form,At(0,0));
			})) { ChangesNothing="it is in use, so the window refuses",User=TrialUser.Administrator },
			new TrialAction("A kind of hardware that is not used is deleted",ArrangeHardware,x => InHardwareSpecs(x,form => {
				Answer(x,nameof(FormOrthoHardwareSpecEdit),y => Press(y,"butDelete_Click"));
				Press(form,"gridMain_CellDoubleClick",form,At(0,1));
			})) { User=TrialUser.Administrator },
			new TrialAction("A kind of hardware moves up",ArrangeHardware,x => InHardwareSpecs(x,form => {
				Get<GridOD>(form,"gridMain").SetSelected(1,true);
				Press(form,"butUp_Click");
			})) { User=TrialUser.Administrator },
			new TrialAction("A kind of hardware moves up in a list with gaps",x => {
				ArrangeHardware(x);
				DataCore.NonQ("UPDATE orthohardwarespec SET ItemOrder=7 WHERE OrthoHardwareSpecNum="+POut.Long(x.Keys["second bracket spec"]));
				OrthoHardwareSpecs.RefreshCache();
			},x => InHardwareSpecs(x,form => {
				Get<GridOD>(form,"gridMain").SetSelected(1,true);
				Press(form,"butUp_Click");
			})) { User=TrialUser.Administrator },
			new TrialAction("An orthodontic prescription is added",ArrangeHardware,x => InOrthoRxs(x,form => {
				Answer(x,nameof(FormOrthoRxEdit),y => {
					Type(y,"textDescription","Trial upper wire");
					Get<OpenPmsDental.UI.ComboBox>(y,"comboHardwareSpec").SetSelectedKey<OrthoHardwareSpec>(x.Keys["wire spec"],z => z.OrthoHardwareSpecNum);
					Press(y,"butUpper_Click");
					Press(y,"butSave_Click");
				});
				Press(form,"butAdd_Click");
			})) { User=TrialUser.Administrator },
			new TrialAction("An orthodontic prescription gets another name",ArrangeHardware,x => InOrthoRxs(x,form => {
				Answer(x,nameof(FormOrthoRxEdit),y => {
					Type(y,"textDescription","Trial brackets, canine to canine");
					Press(y,"butSave_Click");
				});
				Press(form,"gridMain_CellDoubleClick",form,At(0,0));
			})) { User=TrialUser.Administrator },
			new TrialAction("An orthodontic prescription is deleted",ArrangeHardware,x => InOrthoRxs(x,form => {
				Answer(x,nameof(FormOrthoRxEdit),y => Press(y,"butDelete_Click"));
				Press(form,"gridMain_CellDoubleClick",form,At(0,0));
			})) { User=TrialUser.Administrator },
			new TrialAction("An orthodontic prescription moves up",ArrangeHardware,x => InOrthoRxs(x,form => {
				Get<GridOD>(form,"gridMain").SetSelected(1,true);
				Press(form,"butUp_Click");
			})) { User=TrialUser.Administrator },
			#endregion Orthodontic hardware

			#region Orthodontic chart
			new TrialAction("The orthodontic chart is opened and closed",ArrangeOrthoChart,x => InOrthoChart(x,form => Press(form,"butSave_Click"))),
			new TrialAction("Today's visit goes into the orthodontic chart",ArrangeOrthoChart,x => InOrthoChart(x,form => {
				TypeInOrthoChart(x,form,DateTime.Today,"Trial upper wire","16 NiTi");
				TypeInOrthoChart(x,form,DateTime.Today,"Trial hygiene","Good");
				Press(form,"butSave_Click");
			})),
			new TrialAction("An earlier visit in the orthodontic chart is changed",ArrangeOrthoChart,x => InOrthoChart(x,form => {
				TypeInOrthoChart(x,form,DateTime.Today.AddDays(-30),"Trial upper wire","18 SS");
				Press(form,"butSave_Click");
			})) { OpenToAnybody=_arrayOperationsOfOrthoChart },
			new TrialAction("A value of the orthodontic chart is emptied",ArrangeOrthoChart,x => InOrthoChart(x,form => {
				TypeInOrthoChart(x,form,DateTime.Today.AddDays(-30),"Trial hygiene","");
				Press(form,"butSave_Click");
			})) { OpenToAnybody=_arrayOperationsOfOrthoChart },
			new TrialAction("A visit is deleted from the orthodontic chart",ArrangeOrthoChart,x => InOrthoChart(x,form => {
				int row=GetOrthoRow(x,form,DateTime.Today.AddDays(-30));
				if(row<0) {
					return;
				}
				Get<GridOD>(form,"gridMain").SetSelected(new Point(0,row));//its cells are selected, not its rows
				Press(form,"butDelete_Click");
				Press(form,"butSave_Click");
			})) { OpenToAnybody=_arrayOperationsOfOrthoChart },
			new TrialAction("A date is added to the orthodontic chart and filled in",ArrangeOrthoChart,x => InOrthoChart(x,form => {
				AddOrthoDate(x,form,DateTime.Today.AddDays(-7));
				TypeInOrthoChart(x,form,DateTime.Today.AddDays(-7),"Trial upper wire","20 SS");
				Press(form,"butSave_Click");
			})),
			new TrialAction("A date is added to the orthodontic chart, which is then cancelled",ArrangeOrthoChart,x => InOrthoChart(x,form => {
				AddOrthoDate(x,form,DateTime.Today.AddDays(-7));
				form.Close();
			})),
			new TrialAction("The orthodontic chart is changed while its trace is kept",x => {
				ArrangeOrthoChart(x);
				Prefs.UpdateBool(PrefName.OrthoChartLoggingOn,true);
				Prefs.RefreshCache();
			},x => InOrthoChart(x,form => {
				TypeInOrthoChart(x,form,DateTime.Today.AddDays(-30),"Trial upper wire","18 SS");
				Press(form,"butSave_Click");
			})) { OpenToAnybody=_arrayOperationsOfOrthoChart },
			new TrialAction("A tab is added to the orthodontic chart",ArrangeOrthoChart,x => InOrthoTabs(x,form => {
				Answer(x,nameof(FrmOrthoChartTabEdit),y => {
					Type(y,"textTabName","Trial retention");
					Press(y,"butSave_Click");
				});
				Press(form,"butAdd_Click");
				Press(form,"butSave_Click");
			})) { User=TrialUser.Administrator },
			new TrialAction("The tabs of the orthodontic chart change places",ArrangeOrthoChart,x => InOrthoTabs(x,form => {
				Get<GridOD>(form,"gridTabNames").SetSelected(1,true);
				Press(form,"butUp_Click");
				Press(form,"butSave_Click");
			})) { User=TrialUser.Administrator },
			new TrialAction("A column is added to the orthodontic chart",ArrangeOrthoChart,x => InOrthoColumns(x,form => {
				Type(form,"textCustomField","Trial elastics");
				Press(form,"butLeft_Click");
				Press(form,"butSave_Click");
			})) { User=TrialUser.Administrator },
			new TrialAction("The columns of the orthodontic chart change places",ArrangeOrthoChart,x => InOrthoColumns(x,form => {
				Select<DisplayField>(x,form,"gridMain",y => y.DisplayFieldNum==x.Keys["hygiene"]);
				Press(form,"butUp_Click");
				Press(form,"butSave_Click");
			})) { User=TrialUser.Administrator },
			new TrialAction("A column of the orthodontic chart gets another heading and width",ArrangeOrthoChart,x => InOrthoColumns(x,form => {
				Answer(x,nameof(FormDisplayFieldOrthoEdit),y => {
					Type(y,"textDescriptionOverride","Upper");
					Type(y,"textWidth","140");
					Press(y,"butSave_Click");
				});
				Press(form,"gridMain_CellDoubleClick",form,At(0,0));
				Press(form,"butSave_Click");
			})) { User=TrialUser.Administrator },
			new TrialAction("A column is taken out of the orthodontic chart",ArrangeOrthoChart,x => InOrthoColumns(x,form => {
				Select<DisplayField>(x,form,"gridMain",y => y.DisplayFieldNum==x.Keys["hygiene"]);
				Press(form,"butRight_Click");
				Press(form,"butSave_Click");
			})) { User=TrialUser.Administrator },
			new TrialAction("A column is taken off one tab of the orthodontic chart while a hidden tab has it",x => {
				ArrangeOrthoChart(x);
				DataCore.NonQ("UPDATE orthocharttab SET IsHidden=1 WHERE OrthoChartTabNum="+POut.Long(x.Keys["second tab"]));
				OpenPmsDentalBusiness.Crud.OrthoChartTabLinkCrud.Insert(new OrthoChartTabLink { ItemOrder=1,OrthoChartTabNum=x.Keys["second tab"],DisplayFieldNum=x.Keys["hygiene"] });
				RefreshOrthoCaches();
			},x => InOrthoColumns(x,form => {
				Select<DisplayField>(x,form,"gridMain",y => y.DisplayFieldNum==x.Keys["hygiene"]);
				Press(form,"butRight_Click");
				Press(form,"butSave_Click");
			})) { User=TrialUser.Administrator },
			#endregion Orthodontic chart

			#region Perio
			new TrialAction("A periodontal exam is added",ArrangePerio,x => InPerio(x,form => Press(form,"butAdd_Click"))),
			new TrialAction("A periodontal exam is charted",ArrangePerio,x => InPerio(x,form => {
				Press(form,"but3_Click");
				Press(form,"but2_Click");
				Press(form,"but5_Click");
				Press(form,"butBleed_Click");
			})),
			new TrialAction("A periodontal exam gets a note",ArrangePerio,x => InPerio(x,form => {
				Type(form,"textExamNotes","Bleeds more than last time");
				Press(form,"textExamNotes_Leave");
			})),
			new TrialAction("A periodontal exam is charted that somebody deleted meanwhile",ArrangePerio,x => InPerio(x,form => {
				DataCore.NonQ("DELETE FROM periomeasure WHERE PerioExamNum="+POut.Long(x.Keys["exam"]));
				DataCore.NonQ("DELETE FROM perioexam WHERE PerioExamNum="+POut.Long(x.Keys["exam"]));
				Press(form,"but3_Click");
				Press(form,"but2_Click");
				Press(form,"but5_Click");
			})),
			new TrialAction("A periodontal exam is copied",ArrangePerio,x => InPerio(x,form => Press(form,"butCopyPrevious_Click"))) { User=TrialUser.Administrator },
			new TrialAction("A periodontal exam with skipped teeth is copied",x => {
				ArrangePerio(x);
				ToothInitialT.CreateToothInitial(GetPatient(x),"","1",ToothInitialType.Missing);
				PerioMeasureT.CreatePerioMeasure(x.Keys["exam"],PerioSequenceType.SkipTooth,1,toothValue:1);
				PerioMeasureT.CreatePerioMeasure(x.Keys["exam"],PerioSequenceType.SkipTooth,2,toothValue:1);
			},x => InPerio(x,form => Press(form,"butCopyPrevious_Click"))) { User=TrialUser.Administrator },
			new TrialAction("A periodontal exam starts with the practice's depths",x => {
				ArrangePerio(x);
				Prefs.UpdateString(PrefName.PerioDefaultProbeDepths,string.Concat(Enumerable.Repeat("323",64)));
				Prefs.RefreshCache();
			},x => InPerio(x,form => Press(form,"butDefault_Click"))),
			new TrialAction("A periodontal exam starts with the practice's depths, but not for a missing tooth",x => {
				ArrangePerio(x);
				Prefs.UpdateString(PrefName.PerioDefaultProbeDepths,string.Concat(Enumerable.Repeat("323",64)));
				Prefs.RefreshCache();
				ToothInitialT.CreateToothInitial(GetPatient(x),"","1",ToothInitialType.Missing);
			},x => InPerio(x,form => Press(form,"butDefault_Click"))),
			new TrialAction("Two teeth of a periodontal exam are skipped",ArrangePerio,x => InPerio(x,form => {
				ArrayList arrayListTeeth=Get<ArrayList>(Get<ContrPerio>(form,"contrPerio"),"selectedTeeth");
				arrayListTeeth.Add(5);
				arrayListTeeth.Add(28);
				Press(form,"butSkip_Click");
			})),
			new TrialAction("A periodontal exam is deleted",ArrangePerio,x => InPerio(x,form => Press(form,"butDelete_Click"))),
			new TrialAction("A periodontal exam gets another date",ArrangePerio,x => InPerio(x,form => {
				Answer(x,nameof(FormPerioEdit),y => {
					Type(y,"textDate",DateTime.Today.AddDays(-61).ToShortDateString());
					Press(y,"butSave_Click");
				});
				Press(form,"gridODExam_CellDoubleClick",form,At(0,0));
			})),
			new TrialAction("An old periodontal exam gets a note",Start,x => {
				Show(x,new FormPerioEdit { PerioExamCur=PerioExams.GetOnePerioExam(x.Keys["perioexam"]) },form => {
					TypeMore(form,"textBoxNotes","copied from the paper chart");//one row may stand for several kinds
					if(Get<Control>(form,"textDate").Text==DateTime.MinValue.ToShortDateString()) {
						Type(form,"textDate",DateTime.Today.AddYears(-5).ToShortDateString());//the window wants one
					}
					Press(form,"butSave_Click");
				});
			}) { KindsOf="perioexam" },
			#endregion Perio
		};

		public static readonly TrialRace[] Races=new[] {
			new TrialRace("One marks a tooth missing while another turns a tooth",Start,
				x => InChart(x,form => Press(form,"butMissing_Click"),"1"),
				x => InChart(x,form => Press(form,"butRotatePlus_Click"),"9"),
				x => x.Say("Marks",Join(ToothInitials.GetPatientData(x.Keys["patient"]).Select(y => y.ToothNum+" "+y.InitialType).OrderBy(y => y)))),
			new TrialRace("Two start a periodontal exam of the same patient",x => {
				ArrangePerio(x);
				//The window makes the user's three choices when it closes for the first time: two windows of one user at the same moment make them twice, which is not what this is about.
				UserOdFkeyType[] arrayTypes=new[] { UserOdFkeyType.PerioCurrentExamOnly,UserOdFkeyType.PerioShowCurrentProbingOnly,UserOdFkeyType.PerioAutoAdvanceFacialsFirst };
				DataCore.NonQ("DELETE FROM userodpref WHERE FkeyType IN ("+string.Join(",",arrayTypes.Select(y => POut.Int((int)y)))+")");
				foreach(UserOdFkeyType userOdFkeyType in arrayTypes) {
					UserOdPrefs.Insert(new UserOdPref { UserNum=Security.CurUser.UserNum,FkeyType=userOdFkeyType,ValueString="0" });
				}
				UserOdPrefs.RefreshCache();
			},
				x => InPerio(x,form => Press(form,"butAdd_Click")),
				x => InPerio(x,form => Press(form,"butAdd_Click")),
				x => x.Say("Exams",PerioExams.Refresh(x.Keys["patient"]).Count)),
		};

		#region Prescriptions
		private static void ArrangeRx(TrialContext trialContext) {
			Start(trialContext);
			AddRx(trialContext);
		}

		private static void AddRx(TrialContext trialContext) {
			RxDef rxDef=new RxDef { Drug="Trial amoxicillin 500 mg",Sig="One every 8 hours",Disp="21",Refills="0",Notes="",PatientInstruction="Finish them all" };
			trialContext.Keys["template"]=RxDefs.Insert(rxDef);
			trialContext.Keys["rx"]=InsertRx(trialContext,"Trial amoxicillin 500 mg",RxSendStatus.Unsent);
			trialContext.Keys["second rx"]=InsertRx(trialContext,"Trial ibuprofen 400 mg",RxSendStatus.Unsent);
			trialContext.Keys["sent rx"]=InsertRx(trialContext,"Trial chlorhexidine",RxSendStatus.SentElect);
		}

		private static long InsertRx(TrialContext trialContext,string drug,RxSendStatus rxSendStatus) {
			return RxPats.Insert(new RxPat { PatNum=trialContext.Keys["patient"],RxDate=DateTime.Today.AddDays(-14),Drug=drug,Sig="One every 8 hours",Disp="21",Refills="0",
				ProvNum=trialContext.Keys["provider"],Notes="",DosageCode="",ErxGuid="",ErxPharmacyInfo="",PatientInstruction="",SendStatus=rxSendStatus });
		}

		private static void InRxSelect(TrialContext trialContext,Action<FormRxSelect> action) {
			Show(trialContext,new FormRxSelect(GetPatient(trialContext)),action);
		}

		private static void EditRx(TrialContext trialContext,string rx,Action<FormRxEdit> action) {
			RxPat rxPat=RxPats.GetRx(trialContext.Keys[rx]);
			Show(trialContext,new FormRxEdit(Patients.GetPat(rxPat.PatNum),rxPat),action);
		}

		///<summary>What Manage Prescriptions does once the printer took them (FormRxManage.butPrintSelect_Click); nothing is printed here.</summary>
		private static Action<TrialContext> PrintRxs(params string[] arrayRxs) {
			return trialContext => {
				List<RxPat> listRxPats=arrayRxs.Select(x => RxPats.GetRx(trialContext.Keys[x])).ToList();
				if(ClinicalCalls.IsOn()) {
					ClinicalL.TrySave(() => PrescriptionSaves.SavePrinted(listRxPats));
				}
				else {
					foreach(RxPat rxPat in listRxPats) {
						SavePrintedDirect(rxPat,listRxPats.Count>1);
					}
				}
				trialContext.Say("Statuses",Join(listRxPats.Select(x => x.SendStatus.ToString())));
			};
		}

		private static void SavePrintedDirect(RxPat rxPat,bool isPrintedLineFirst) {
			string printed="Printed as: "+rxPat.RxDate.ToShortDateString()+","+rxPat.Drug+","+RecordReferenceText.Of(RecordKind.Provider,rxPat.ProvNum)+",Disp:"+rxPat.Disp
				+",Refills:"+rxPat.Refills;
			if(isPrintedLineFirst) {
				SecurityLogs.MakeLogEntry(EnumPermType.RxEdit,rxPat.PatNum,printed,rxPat.RxNum,rxPat.DateTStamp);
			}
			if(rxPat.SendStatus!=RxSendStatus.InElectQueue && rxPat.SendStatus!=RxSendStatus.SentElect) {
				if(rxPat.SendStatus!=RxSendStatus.Printed) {
					SecurityLogs.MakeLogEntry(EnumPermType.RxEdit,rxPat.PatNum,"Send Status of Rx "+rxPat.Drug+" changed from "+rxPat.SendStatus+" to Printed",rxPat.RxNum,rxPat.DateTStamp);
				}
				rxPat.SendStatus=RxSendStatus.Printed;
				RxPats.Update(rxPat);
			}
			if(!isPrintedLineFirst) {
				SecurityLogs.MakeLogEntry(EnumPermType.RxEdit,rxPat.PatNum,printed,rxPat.RxNum,rxPat.DateTStamp);
			}
		}
		#endregion Prescriptions

		#region Electronic prescribing
		///<summary>Somebody here has a number at DoseSpot, and NewCrop is used for a year.</summary>
		private static void ArrangeErx(TrialContext trialContext) {
			Start(trialContext);
			Prefs.UpdateString(PrefName.ElectronicRxDateStartedUsing131,POut.DateT(DateTime.Today.AddYears(-1),false));
			Prefs.RefreshCache();
			Userod userod=OpenPmsDentalBusiness.Crud.UserodCrud.SelectOne("SELECT * FROM userod WHERE UserName='trialprescriber'")
				??new Userod { UserName="trialprescriber",Password="" };//a user nobody signs in as: the password's salt would be another one on each side
			userod.ProvNum=trialContext.Keys["provider"];
			if(userod.UserNum==0) {
				userod.UserNum=OpenPmsDentalBusiness.Crud.UserodCrud.Insert(userod);
			}
			else {
				OpenPmsDentalBusiness.Crud.UserodCrud.Update(userod);
			}
			Userods.RefreshCache();
			long programNum=Programs.GetCur(ProgramName.eRx).ProgramNum;
			DataCore.NonQ("DELETE FROM userodpref WHERE FkeyType="+POut.Int((int)UserOdFkeyType.Program)+" AND Fkey="+POut.Long(programNum));
			UserOdPrefs.Insert(new UserOdPref { UserNum=userod.UserNum,Fkey=programNum,FkeyType=UserOdFkeyType.Program,ValueString=PRESCRIBER.ToString() });
			UserOdPrefs.RefreshCache();
		}

		private static void ArrangeNewCropStored(TrialContext trialContext) {
			ArrangeErx(trialContext);
			List<RxPat> listRxPats=new List<RxPat>();
			OpenPmsDentalBusiness.NewCrop.StorePrescriptions(trialContext.Keys["patient"],MakeNewCrop(trialContext,NEWCROP_GUID,"One daily",""),ref listRxPats);
		}

		private static void ArrangeDoseSpotStored(TrialContext trialContext) {
			ArrangeErx(trialContext);
			DoseSpot.SyncDirect(GetPatient(trialContext),new List<DoseSpotMedicationWrapper> { MakeDoseSpot(1,DoseSpotREST.PrescriptionStatus.eRxSent) },x => "Trial pharmacy");
		}

		private static string MakeNewCrop(TrialContext trialContext,string guid,string sig,string notes) {
			return "<NewDataSet><Table><ExternalPatientID>"+trialContext.Keys["patient"]+"</ExternalPatientID><PrescriptionGuid>"+guid+"</PrescriptionGuid>"
				+"<PrescriptionDate>"+DateTime.Today.AddDays(-1).ToString("yyyy-MM-ddTHH:mm:ss")+"</PrescriptionDate><DrugInfo>Trial cephalexin 250 mg Cap</DrugInfo>"
				+"<DrugName>Trial cephalexin</DrugName><GenericName>Trial cephalexin</GenericName><ExternalPhysicianID>"+trialContext.Keys["provider"]+"</ExternalPhysicianID>"
				+"<ExternalUserID>"+trialContext.Keys["provider"]+"</ExternalUserID><FinalDestinationType>3</FinalDestinationType><DeaClassCode>0</DeaClassCode>"
				+"<PatientFriendlySIG>"+sig+"</PatientFriendlySIG>"+(notes=="" ? "" : "<PrescriptionNotes>"+notes+"</PrescriptionNotes>")
				+"<Dispense>10</Dispense><Refills>1</Refills><RxCUI>2231</RxCUI><PharmacyFullInfo>Trial pharmacy</PharmacyFullInfo></Table></NewDataSet>";
		}

		private static void AnswerOfNewCrop(TrialContext trialContext,string xml) {
			List<RxPat> listRxPats=new List<RxPat>();
			trialContext.Say("Stored",OpenPmsDentalBusiness.NewCrop.StorePrescriptions(trialContext.Keys["patient"],xml,ref listRxPats));
			trialContext.Say("New",Join(listRxPats.Select(x => x.Drug)));
		}

		private static DoseSpotMedicationWrapper MakeDoseSpot(int id,DoseSpotREST.PrescriptionStatus prescriptionStatus,int prescriberId=PRESCRIBER,
			DoseSpotREST.MedicationStatus medicationStatus=DoseSpotREST.MedicationStatus.Active,DateTime? dateInactive=null)
		{
			return new DoseSpotMedicationWrapper(new DoseSpotPrescription { PrescriptionId=id,Status=prescriptionStatus,MedicationStatus=medicationStatus,PrescriberId=prescriberId,
				DisplayName="Trial medication "+id,GenericProductName="Trial generic "+id,Directions="One daily",Quantity="0",Refills="1",WrittenDate=DateTime.Today.AddDays(-2),PharmacyId=6,
				RxCUI="2231",Schedule="2",DateInactive=dateInactive },null);
		}

		///<summary>What DoseSpot.SyncPrescriptionsFromDoseSpot does with the service's answer.</summary>
		private static void AnswerOfDoseSpot(TrialContext trialContext,params DoseSpotMedicationWrapper[] arrayMedications) {
			Patient patient=GetPatient(trialContext);
			List<RxPat> listRxPats=new List<RxPat>();
			if(ClinicalCalls.IsRouted()) {
				MethodInfo methodInfo=typeof(DoseSpot).GetMethod("GetPrescriber",BindingFlags.Static|BindingFlags.NonPublic)!;
				trialContext.Say("Changed",DoseSpot.SyncRouted(patient,arrayMedications.ToList(),x => "Trial pharmacy",
					(prescriberId,y) => ((long,bool)?)methodInfo.Invoke(null,new object[] { prescriberId,y }),x => listRxPats.AddRange(x)));
			}
			else {
				trialContext.Say("Changed",DoseSpot.SyncDirect(patient,arrayMedications.ToList(),x => "Trial pharmacy",x => listRxPats.AddRange(x)));
			}
			trialContext.Say("New",Join(listRxPats.Select(x => x.Drug).OrderBy(x => x)));
		}

		///<summary>What the chart writes once the service's window is open (ControlChart.Tool_eRx_Click); the window itself asks the service.</summary>
		private static void OpenErx(TrialContext trialContext,ErxOption erxOption,string logText) {
			long patNum=trialContext.Keys["patient"];
			long provNum=trialContext.Keys["provider"];
			if(ClinicalCalls.IsOn()) {
				ClinicalL.TrySave(() => PrescriptionSaves.RecordErxOpened(patNum,provNum,erxOption,"The request without its credentials"));
				return;
			}
			SecurityLogs.MakeLogEntry(EnumPermType.RxCreate,patNum,logText+" "+Providers.GetAbbr(provNum));
			ErxLogs.Insert(new ErxLog { PatNum=patNum,ProvNum=provNum,MsgText="The request without its credentials",UserNum=Security.CurUser.UserNum });
		}

		///<summary>What DoseSpot.SyncPrescriptionsToDoseSpot stores of the number the service answered.</summary>
		private static void StoreDoseSpotNumber(TrialContext trialContext,string medication) {
			const long NUMBER=5512;
			MedicationPat medicationPat=MedicationPats.GetOne(trialContext.Keys[medication]);
			if(ClinicalCalls.IsRouted()) {
				PrescriptionSaves.SetErxGuid(medicationPat,NUMBER);
			}
			else {
				RxPat? rxPat=medicationPat.ErxGuid.StartsWith(Erx.UnsentPrefix) ? RxPats.GetErxByIdForPat(medicationPat.ErxGuid,medicationPat.PatNum) : null;
				medicationPat.ErxGuid=Erx.OpenDentalErxPrefix+NUMBER;
				if(rxPat!=null) {
					rxPat.ErxGuid=medicationPat.ErxGuid;
					RxPats.Update(rxPat);
				}
				MedicationPats.Update(medicationPat);
			}
			trialContext.Say("Number",medicationPat.ErxGuid);
		}
		#endregion Electronic prescribing

		#region Tooth chart
		///<summary>A missing, a hidden, a turned and a primary tooth, a line and a text.</summary>
		private static void ArrangeTeeth(TrialContext trialContext) {
			Start(trialContext);
			Patient patient=GetPatient(trialContext);
			ToothInitialT.CreateToothInitial(patient,"","1",ToothInitialType.Missing);
			ToothInitialT.CreateToothInitial(patient,"","32",ToothInitialType.Hidden);
			ToothInitialT.CreateToothInitial(patient,"","9",ToothInitialType.Rotate,movement:20);
			ToothInitialT.CreateToothInitial(patient,"","A",ToothInitialType.Primary);
			ToothInitialT.CreateToothInitial(patient,"50,50;60,60","",ToothInitialType.Drawing,Color.Black);
			ToothInitial toothInitial=new ToothInitial { PatNum=patient.PatNum,InitialType=ToothInitialType.Text,ColorDraw=Color.Black };
			toothInitial.SetText(new PointF(),"Seen by the specialist");
			ToothInitials.Insert(toothInitial);
		}

		///<summary>The chart of the patient with these teeth chosen.</summary>
		private static void InChart(TrialContext trialContext,Action<ControlChart> action,params string[] arrayTeeth) {
			ChartHost.InChart(trialContext.Keys["patient"],controlChart => {
				SelectTeeth(controlChart,arrayTeeth);
				action(controlChart);
			});
		}

		private static void SelectTeeth(ControlChart controlChart,string[] arrayTeeth) {
			object toothChartRelay=Get<object>(controlChart,"_toothChartRelay");
			foreach(string tooth in arrayTeeth) {
				toothChartRelay.GetType().GetMethod("SetSelected",new[] { typeof(string),typeof(bool) })!.Invoke(toothChartRelay,new object[] { tooth,true });
			}
		}

		///<summary>What the tooth chart tells the chart when a line was drawn, or one was touched with this tool.</summary>
		private static void Draw(ControlChart controlChart,string radio,string segment) {
			Get<RadioButton>(controlChart,radio).Checked=true;
			Type type=typeof(ControlChart).GetMethod("toothChart_SegmentDrawn",BindingFlags.Instance|BindingFlags.NonPublic)!.GetParameters()[1].ParameterType;//of the tooth chart's own project
			Press(controlChart,"toothChart_SegmentDrawn",controlChart,Activator.CreateInstance(type,segment));
		}
		#endregion Tooth chart

		#region Orthodontic hardware
		///<summary>Two brackets a month ago, the kinds of hardware and two prescriptions. The lists are the action's own.</summary>
		private static void ArrangeHardware(TrialContext trialContext) {
			Start(trialContext);
			DataCore.NonQ("DELETE FROM orthohardware");
			DataCore.NonQ("DELETE FROM orthorx");
			DataCore.NonQ("DELETE FROM orthohardwarespec");
			trialContext.Keys["bracket spec"]=AddHardwareSpec(EnumOrthoHardwareType.Bracket,"Trial steel bracket",0);
			trialContext.Keys["second bracket spec"]=AddHardwareSpec(EnumOrthoHardwareType.Bracket,"Trial gold bracket",1);
			trialContext.Keys["wire spec"]=AddHardwareSpec(EnumOrthoHardwareType.Wire,"Trial 16 NiTi",0);
			trialContext.Keys["elastic spec"]=AddHardwareSpec(EnumOrthoHardwareType.Elastic,"Trial class II",0);
			OrthoHardwareSpecs.RefreshCache();
			OrthoRxs.Insert(new OrthoRx { Description="Trial brackets of the canines",OrthoHardwareSpecNum=trialContext.Keys["bracket spec"],ToothRange="6,11",ItemOrder=0 });
			OrthoRxs.Insert(new OrthoRx { Description="Trial wire of the upper front",OrthoHardwareSpecNum=trialContext.Keys["wire spec"],ToothRange="6-11",ItemOrder=1 });
			OrthoRxs.RefreshCache();
			trialContext.Keys["hardware"]=AddHardware(trialContext,"7");
			AddHardware(trialContext,"8");
		}

		private static long AddHardwareSpec(EnumOrthoHardwareType enumOrthoHardwareType,string description,int itemOrder) {
			return OrthoHardwareSpecs.Insert(new OrthoHardwareSpec { OrthoHardwareType=enumOrthoHardwareType,Description=description,ItemColor=Color.Silver,ItemOrder=itemOrder });
		}

		private static long AddHardware(TrialContext trialContext,string tooth) {
			return OrthoHardwares.Insert(new OrthoHardware { PatNum=trialContext.Keys["patient"],DateExam=DateTime.Today.AddDays(-30),OrthoHardwareType=EnumOrthoHardwareType.Bracket,
				OrthoHardwareSpecNum=trialContext.Keys["bracket spec"],ToothRange=tooth,Note="" });
		}

		///<summary>The chart with Show Ortho ticked and the Hardware tab chosen.</summary>
		private static void InOrtho(TrialContext trialContext,Action<ControlChart> action,params string[] arrayTeeth) {
			InChart(trialContext,controlChart => {
				Get<OpenPmsDental.UI.CheckBox>(controlChart,"checkShowOrtho").Checked=true;
				Press(controlChart,"checkShowOrtho_Click");
				SelectTeeth(controlChart,arrayTeeth);
				action(controlChart);
			});
		}

		private static void EditHardware(TrialContext trialContext,Action<FormOrthoHardwareEdit> action) {
			OrthoHardware orthoHardware=OpenPmsDentalBusiness.Crud.OrthoHardwareCrud.SelectOne(trialContext.Keys["hardware"]);
			Show(trialContext,new FormOrthoHardwareEdit { OrthoHardwareCur=orthoHardware },action);
		}

		private static void InHardwareSpecs(TrialContext trialContext,Action<FormOrthoHardwareSpecs> action) {
			Show(trialContext,new FormOrthoHardwareSpecs(),action);
		}

		private static void InOrthoRxs(TrialContext trialContext,Action<FormOrthoRxSetup> action) {
			Show(trialContext,new FormOrthoRxSetup(),action);
		}
		#endregion Orthodontic hardware

		#region Orthodontic chart
		///<summary>Two tabs, three columns and a visit a month ago. The tabs and the columns are the action's own.</summary>
		private static void ArrangeOrthoChart(TrialContext trialContext) {
			Start(trialContext);
			Prefs.UpdateBool(PrefName.OrthoChartLoggingOn,false);
			Prefs.RefreshCache();
			DataCore.NonQ("DELETE FROM orthocharttablink");
			DataCore.NonQ("DELETE FROM orthocharttab");
			DataCore.NonQ("DELETE FROM displayfield WHERE Category="+POut.Int((int)DisplayFieldCategory.OrthoChart));
			trialContext.Keys["tab"]=OpenPmsDentalBusiness.Crud.OrthoChartTabCrud.Insert(new OrthoChartTab { TabName="Trial visits",ItemOrder=0 });
			trialContext.Keys["second tab"]=OpenPmsDentalBusiness.Crud.OrthoChartTabCrud.Insert(new OrthoChartTab { TabName="Trial start",ItemOrder=1 });
			trialContext.Keys["wire"]=AddColumn("Trial upper wire",0);
			trialContext.Keys["hygiene"]=AddColumn("Trial hygiene",1);
			trialContext.Keys["class"]=AddColumn("Trial class",2);
			LinkColumn(trialContext,"tab","wire",0);
			LinkColumn(trialContext,"tab","hygiene",1);
			LinkColumn(trialContext,"second tab","class",0);
			RefreshOrthoCaches();
			OrthoChartRow orthoChartRow=new OrthoChartRow { PatNum=trialContext.Keys["patient"],ProvNum=trialContext.Keys["provider"],DateTimeService=DateTime.Today.AddDays(-30),
				UserNum=Security.CurUser?.UserNum??0,Signature="" };
			trialContext.Keys["visit"]=OrthoChartRows.Insert(orthoChartRow);
			AddOrthoValue(trialContext,"Trial upper wire","14 NiTi");
			AddOrthoValue(trialContext,"Trial hygiene","Fair");
		}

		private static long AddColumn(string description,int itemOrder) {
			return DisplayFields.Insert(new DisplayField("",100,DisplayFieldCategory.OrthoChart) { Description=description,ItemOrder=itemOrder,PickList="",DescriptionOverride="" });
		}

		private static void LinkColumn(TrialContext trialContext,string tab,string column,int itemOrder) {
			OpenPmsDentalBusiness.Crud.OrthoChartTabLinkCrud.Insert(new OrthoChartTabLink { OrthoChartTabNum=trialContext.Keys[tab],DisplayFieldNum=trialContext.Keys[column],ItemOrder=itemOrder });
		}

		private static void RefreshOrthoCaches() {
			DisplayFields.RefreshCache();
			OrthoChartTabs.RefreshCache();
			OrthoChartTabLinks.RefreshCache();
		}

		private static void AddOrthoValue(TrialContext trialContext,string fieldName,string fieldValue) {
			OpenPmsDentalBusiness.Crud.OrthoChartCrud.Insert(new OrthoChart { PatNum=trialContext.Keys["patient"],DateService=DateTime.Today.AddDays(-30),FieldName=fieldName,FieldValue=fieldValue,
				ProvNum=trialContext.Keys["provider"],OrthoChartRowNum=trialContext.Keys["visit"] });
		}

		///<summary>Beside the program, as the chart opens it.</summary>
		private static void InOrthoChart(TrialContext trialContext,Action<FormOrthoChart> action) {
			FormOrthoChart formOrthoChart=new FormOrthoChart(GetPatient(trialContext));
			formOrthoChart.Show();
			TasksCommlogWindows.InWindow(trialContext,formOrthoChart,action);
		}

		private static int GetOrthoRow(TrialContext trialContext,FormOrthoChart form,DateTime date) {
			WaitForReads();//it opens before its rows are there
			int row=Get<GridOD>(form,"gridMain").ListGridRows.FindIndex(x => x.Tag is OrthoChartRow orthoChartRow && orthoChartRow.DateTimeService.Date==date);
			if(row<0) {
				trialContext.Say("The date is not shown",true);
			}
			return row;
		}

		///<summary>Types a value in the grid and leaves the cell.</summary>
		private static void TypeInOrthoChart(TrialContext trialContext,FormOrthoChart form,DateTime date,string column,string text) {
			GridOD gridMain=Get<GridOD>(form,"gridMain");
			int row=GetOrthoRow(trialContext,form,date);
			int col=Enumerable.Range(0,gridMain.Columns.Count).Where(x => gridMain.Columns[x].Tag as string==column).DefaultIfEmpty(-1).First();
			if(row<0 || col<0) {
				return;
			}
			gridMain.ListGridRows[row].Cells[col].Text=text;
			Press(form,"gridMain_CellLeave",form,At(col,row));
		}

		private static void AddOrthoDate(TrialContext trialContext,FormOrthoChart form,DateTime date) {
			Answer(trialContext,nameof(FrmOrthoChartAddDate),x => {
				Type(x,"textDate",date.ToShortDateString());
				Press(x,"butSave_Click");
			});
			Press(form,"butAdd_Click");
		}

		private static void InOrthoTabs(TrialContext trialContext,Action<FormOrthoChartSetup> action) {
			Show(trialContext,new FormOrthoChartSetup(),action);
		}

		private static void InOrthoColumns(TrialContext trialContext,Action<FormDisplayFieldsOrthoChart> action) {
			Show(trialContext,new FormDisplayFieldsOrthoChart(),action);
		}
		#endregion Orthodontic chart

		#region Perio
		///<summary>An exam two months ago with the depths of two teeth.</summary>
		private static void ArrangePerio(TrialContext trialContext) {
			Start(trialContext);
			long perioExamNum=PerioExamT.CreatePerioExam(trialContext.Keys["patient"],DateTime.Today.AddDays(-60),trialContext.Keys["provider"],"First exam").PerioExamNum;
			trialContext.Keys["exam"]=perioExamNum;
			PerioMeasureT.CreatePerioMeasure(perioExamNum,PerioSequenceType.Probing,3,mbValue:3,bValue:2,dbValue:4,mlValue:3,lValue:2,dlValue:3);
			PerioMeasureT.CreatePerioMeasure(perioExamNum,PerioSequenceType.Probing,14,mbValue:4,bValue:3,dbValue:5,mlValue:3,lValue:3,dlValue:4);
		}

		private static void InPerio(TrialContext trialContext,Action<FormPerio> action) {
			Show(trialContext,new FormPerio(GetPatient(trialContext)),action);
		}
		#endregion Perio
	}
}
