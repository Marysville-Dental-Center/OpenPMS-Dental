// The setup lists area, part 1: the lists whose window saves one record: zip codes, contacts, letters, sites, counties, equipment, certifications, pharmacies, custom words,
// definitions and what else is a row by itself.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Windows.Forms;
using CodeBase;
using OpenPmsDental;
using OpenPmsDental.UI;
using OpenPmsDentalBusiness;
using static ApiTrialTests.Actions.InsuranceSetupRows;
using static ApiTrialTests.WindowParts;

namespace ApiTrialTests.Actions {
	public static class SetupListsActions {
		private const int DAYS_EQUIPMENT=365;

		public static readonly TrialAction[] Actions=new[] {
			#region Zip codes, states, counties, sites
			Make("A zip code is added",EnumPermType.None,x => { },x => {
				x.Windows[nameof(FrmZipCodeEdit)]=form => {
					Type(form,"textZip","97399");
					Type(form,"textCity","Exampleville");
					Type(form,"textState","OR");
					Press(form,"butSave_Click");
				};
				InWpf(x,new FrmZipCodes(),form => Press(form,"butAdd_Click"));
			}),
			Make("A zip code is changed",EnumPermType.None,x => x.Keys["zipcode"]=NewZipCode(),EditZipCode),
			Make("A zip code is deleted",EnumPermType.None,x => x.Keys["zipcode"]=NewZipCode(),x => InWpf(x,new FrmZipCodes(),form => {
				Get<WpfControls.UI.Grid>(form,"gridZipCode").SetSelected(Get<List<ZipCode>>(form,"_listZipCodes").FindIndex(y => y.ZipCodeNum==x.Keys["zipcode"]),true);
				Press(form,"butDelete_Click");
			})),
			Make("An old zip code is changed",EnumPermType.None,x => { },EditZipCode).On("zipcode"),
			Setup("A state is added",x => { },x => {
				x.Windows[nameof(FormStateAbbrEdit)]=form => {
					Type(form,"textAbbr","XE");
					Type(form,"textDescription","Example State");
					Press(form,"butSave_Click");
				};
				Show(x,new FormStateAbbrs(),form => Press(form,"butAdd_Click"));
			}),
			Setup("A state is changed",x => { },x => EditState(x,form => {
				Type(form,"textDescription","Example State");
				Press(form,"butSave_Click");
			})),
			Setup("A state is deleted",x => { },x => EditState(x,form => Press(form,"butDelete_Click"))),
			Setup("A county is added",x => { },x => {
				x.Windows[nameof(FrmCountyEdit)]=form => {
					Type(form,"textCountyName","Example County");
					Type(form,"textCountyCode","EX");
					Press(form,"butSave_Click");
				};
				Show(x,new FormCounties(),form => Press(form,"butAdd_Click"));
			}),
			Setup("A county is renamed",ArrangeCounty,x => InCounties(x,form => {
				x.Windows[nameof(FrmCountyEdit)]=y => {
					Type(y,"textCountyName","Example County West");
					Press(y,"butSave_Click");
				};
				Press(form,"listCounties_DoubleClick");
			})),
			Setup("A county is deleted",ArrangeCounty,x => InCounties(x,form => Press(form,"butDelete_Click"))),
			Setup("The county of a patient is not deleted",x => {
				ArrangeCounty(x);
				Patient patient=Rows.NewPatient();
				Patient patientOld=patient.Copy();
				patient.County="Example County";
				Patients.Update(patient,patientOld);
			},x => InCounties(x,form => Press(form,"butDelete_Click"))).Idle("the window refuses a county in use"),
			Setup("An old county is changed",x => { },x => {
				x.Windows[nameof(FrmCountyEdit)]=y => {
					Type(y,"textCountyName","Example County West");
					Press(y,"butSave_Click");
				};
				County county=OpenPmsDentalBusiness.Crud.CountyCrud.SelectOne(x.Keys["county"]);
				county.CountyNameOld=county.CountyName;//as the list reads it
				new FrmCountyEdit { CountyCur=county }.ShowDialog();
			}).On("county"),
			Setup("A site is added",x => { },x => {
				x.Windows[nameof(FrmSiteEdit)]=form => {
					Type(form,"textDescription","Example School");
					Type(form,"textNote","Ask at the desk.");
					Press(form,"butSave_Click");
				};
				InWpf(x,new FrmSites(),form => Press(form,"butAdd_Click"));
			}),
			Setup("A site is changed",ArrangeSite,x => EditSite(x,form => {
				Type(form,"textDescription","Example School West");
				Press(form,"butSave_Click");
			})),
			Setup("A site is deleted",ArrangeSite,x => EditSite(x,form => Press(form,"butDelete_Click"))),
			Setup("An old site is changed",x => { },x => EditSite(x,form => {
				Type(form,"textCity","Salem");
				Type(form,"textDescription","Example School West");
				Press(form,"butSave_Click");
			})).On("site"),
			#endregion Zip codes, states, counties, sites
			#region Contacts, letters, words, pharmacies
			Make("A contact is added",EnumPermType.None,x => { },x => {
				x.Windows[nameof(FormContactEdit)]=form => {
					Type(form,"textLName","Exampleton");
					Type(form,"textFName","Alex");
					Type(form,"textWkPhone","(503)555-0110");
					Press(form,"butSave_Click");
				};
				Show(x,new FormContacts(),form => {
					Get<OpenPmsDental.UI.ListBox>(form,"listCategory").SelectedIndex=0;
					Press(form,"butAdd_Click");
				});
			}),
			Make("A contact is changed",EnumPermType.None,ArrangeContact,x => EditContact(x,form => {
				Type(form,"textNotes","Calls back in the afternoon.");
				Press(form,"butSave_Click");
			})),
			Make("A contact is deleted",EnumPermType.None,ArrangeContact,x => EditContact(x,form => Press(form,"butDelete_Click"))),
			//The list shows the contacts of a category, so one without a category is never opened.
			Make("An old contact is changed",EnumPermType.None,x => DataCore.NonQ("UPDATE contact SET Category="+POut.Long(Defs.GetDefsForCategory(DefCat.ContactCategories,true)[0].DefNum)
				+" WHERE ContactNum="+POut.Long(x.Keys["contact"])),x => EditContact(x,form => {
				Type(form,"textLName","Exampleton");
				Press(form,"butSave_Click");
			})).On("contact"),
			Make("A letter is added",EnumPermType.None,x => { },x => {
				x.Windows[nameof(FormLetterEdit)]=form => SaveLetter(form,"Example Letter");
				Show(x,new FormLetters(),form => Press(form,"butAdd_Click"));
			}),
			Make("A letter is changed",EnumPermType.None,ArrangeLetter,x => {
				x.Windows[nameof(FormLetterEdit)]=form => SaveLetter(form,"Example Letter Two");
				InLetters(x,form => Press(form,"butEdit_Click"));
			}),
			Make("A letter is deleted",EnumPermType.None,ArrangeLetter,x => InLetters(x,form => Press(form,"butDelete_Click"))),
			Make("An old letter is changed",EnumPermType.None,x => { },x => Show(x,new FormLetterEdit { LetterCur=OpenPmsDentalBusiness.Crud.LetterCrud.SelectOne(x.Keys["letter"]) },
				form => SaveLetter(form,"Example Letter Two"))).On("letter"),
			Make("A word is added to the spelling list",EnumPermType.None,x => { },x => Show(x,new FormSpellCheck(),form => {
				Type(form,"textCustom","examplodontics");
				Press(form,"butAdd_Click");
			})),
			Make("A word of the spelling list is changed",EnumPermType.None,ArrangeWord,x => InWords(x,(form,row) => {
				x.Windows["InputBox"]=y => {
					Get<List<System.Windows.Controls.UserControl>>(y,"ListControls").OfType<WpfControls.UI.TextBox>().First().Text="examplodontist";
					Press(y,"butOK_Click");
				};
				Press(form,"gridMain_CellDoubleClick",form,Click(0,row));
			})),
			Make("A word of the spelling list is deleted",EnumPermType.None,ArrangeWord,x => InWords(x,(form,row) => Press(form,"butDelete_Click"))),
			Make("A pharmacy is added",EnumPermType.None,x => { },x => {
				x.Windows[nameof(FormPharmacyEdit)]=form => {
					Type(form,"textStoreName","Example Pharmacy");
					Type(form,"textPhone","(503)555-0120");
					Get<ComboBoxClinicPicker>(form,"comboClinic").ListClinicNumsSelected=new List<long> { Rows.CLINIC,Rows.CLINIC+1 };
					Press(form,"butSave_Click");
				};
				Show(x,new FormPharmacies(),form => Press(form,"butAdd_Click"));
			}),
			Make("A pharmacy is changed",EnumPermType.None,ArrangePharmacy,x => EditPharmacy(x,form => {
				Type(form,"textAddress","10 First Street");
				Get<ComboBoxClinicPicker>(form,"comboClinic").ListClinicNumsSelected=new List<long> { Rows.CLINIC+1 };
				Press(form,"butSave_Click");
			})),
			Make("A pharmacy is deleted",EnumPermType.None,ArrangePharmacy,x => EditPharmacy(x,form => Press(form,"butDelete_Click"))),
			Make("An old pharmacy is changed",EnumPermType.None,x => { },x => EditPharmacy(x,form => {
				Type(form,"textStoreName","Example Pharmacy");
				Press(form,"butSave_Click");
			})).On("pharmacy"),
			#endregion Contacts, letters, words, pharmacies
			#region Equipment, certifications
			MakeSetup("Equipment is added",EnumPermType.EquipmentSetup,x => { },x => {
				x.Windows[nameof(FormEquipmentEdit)]=form => {
					Type(form,"textDescription","Example Compressor");
					Type(form,"textSerialNumber","EX-1");//the window makes a random one
					Type(form,"textPurchaseCost","1200.50");
					Press(form,"butSave_Click");
				};
				Show(x,new FormEquipment(),form => Press(form,"butAdd_Click"));
			}),
			MakeSetup("Equipment is sold",EnumPermType.EquipmentSetup,ArrangeEquipment,x => EditEquipment(x,form => {
				Type(form,"textDateSold",DateTime.Today.ToShortDateString());
				Press(form,"butSave_Click");
			})),
			new TrialAction("Equipment is deleted",x => {
				ArrangeEquipment(x);
				x.Kept["equipment"]=OpenPmsDentalBusiness.Crud.EquipmentCrud.SelectOne(x.Keys["equipment"]);
			},x => EditEquipment(x,form => Press(form,"butDelete_Click"))) { User=TrialUser.Administrator,Permission=EnumPermType.EquipmentDelete,DaysAgo=DAYS_EQUIPMENT,
				ChangeBack=x => OpenPmsDentalBusiness.Crud.EquipmentCrud.Insert((Equipment)x.Kept["equipment"],true) },
			MakeSetup("Old equipment is changed",EnumPermType.EquipmentSetup,x => { },x => EditEquipment(x,form => {
				if(Get<Control>(form,"textDatePurchased").Text=="") {
					Type(form,"textDatePurchased",DateTime.Today.AddYears(-1).ToShortDateString());//the window asks for one
				}
				Type(form,"textLocation","Back room");
				Press(form,"butSave_Click");
			})).On("equipment"),
			MakeSetup("A certification is added",EnumPermType.CertificationSetup,ArrangeCertCategory,x => {
				x.Windows[nameof(FormCertificationEdit)]=form => {
					Type(form,"textDescription","Example Certification");
					Press(form,"butSave_Click");
				};
				InCertSetup(x,form => Press(form,"butAdd_Click"));
			}),
			MakeSetup("A certification is changed",EnumPermType.CertificationSetup,ArrangeCert,x => EditCert(x,form => {
				Type(form,"textDescription","Example Certification Two");
				Press(form,"butSave_Click");
			})),
			MakeSetup("A certification is deleted",EnumPermType.CertificationSetup,ArrangeCert,x => EditCert(x,form => Press(form,"butDelete_Click"))),
			MakeSetup("A certification is moved up",EnumPermType.CertificationSetup,ArrangeCert,x => InCertSetup(x,form => {
				Get<GridOD>(form,"gridMain").SetSelected(1,true);
				Press(form,"butUp_Click");
			})),
			MakeSetup("An employee gets a certification",EnumPermType.CertificationEmployee,ArrangeCert,x => EditCertEmployee(x,new CertEmployee { IsNew=true },form => {
				Press(form,"butToday_Click");
				Type(form,"textNote","Passed.");
				Press(form,"butSave_Click");
			})),
			MakeSetup("The certification of an employee is changed",EnumPermType.CertificationEmployee,ArrangeCertEmployee,x => EditCertEmployee(x,CertEmployees.GetOne(x.Keys["cert"],x.Keys["employee"]),form => {
				Type(form,"textNote","Renewed.");
				Press(form,"butSave_Click");
			})),
			MakeSetup("The certification of an employee is deleted",EnumPermType.CertificationEmployee,ArrangeCertEmployee,
				x => EditCertEmployee(x,CertEmployees.GetOne(x.Keys["cert"],x.Keys["employee"]),form => Press(form,"butDelete_Click"))),
			#endregion Equipment, certifications
			#region Appointment fields, colours, questions, quick buttons, queries
			Setup("An appointment field is added",x => { },x => {
				x.Windows[nameof(FrmApptFieldDefEdit)]=form => {
					Type(form,"textName","Example Field");
					Press(form,"butSave_Click");
				};
				Show(x,new FormApptFieldDefs(),form => Press(form,"butAdd_Click"));
			}),
			Setup("An appointment field is renamed",ArrangeApptFields,x => InApptFields(x,form => {
				x.Windows[nameof(FrmApptFieldDefEdit)]=y => {
					Type(y,"textName","Example Field Renamed");
					Press(y,"butSave_Click");
				};
				Press(form,"listMain_DoubleClick");
			})),
			Setup("An appointment field is deleted",ArrangeApptFields,x => InApptFields(x,form => {
				x.Windows[nameof(FrmApptFieldDefEdit)]=y => Press(y,"buttonDelete_Click");
				Press(form,"listMain_DoubleClick");
			})),
			Setup("An appointment field is moved up",ArrangeApptFields,x => InApptFields(x,form => Press(form,"butUp_Click"))),
			Setup("A colour of procedures is added",x => { },x => {
				x.Windows[nameof(FormProcApptColorEdit)]=form => {
					Type(form,"textCodeRange","D2740-D2799");
					Press(form,"butSave_Click");
				};
				Show(x,new FormProcApptColors(),form => Press(form,"butAdd_Click"));
			}),
			Setup("A colour of procedures is changed",ArrangeColor,x => EditColor(x,form => {
				Type(form,"textCodeRange","D2740");
				Get<OpenPmsDental.UI.CheckBox>(form,"checkPrevDate").Checked=true;
				Press(form,"butSave_Click");
			})),
			Setup("A colour of procedures is deleted",ArrangeColor,x => EditColor(x,form => Press(form,"butDelete_Click"))),
			Setup("A question is added",x => { },x => {
				x.Windows[nameof(FormQuestionDefEdit)]=form => SaveQuestion(form,"Do you grind your teeth?");
				Show(x,new FormQuestionDefs(),form => Press(form,"butAdd_Click"));
			}),
			Setup("A question is changed",ArrangeQuestions,x => EditQuestion(x,form => SaveQuestion(form,"Do you clench your teeth?"))),
			Setup("A question is deleted",ArrangeQuestions,x => EditQuestion(x,form => Press(form,"buttonDelete_Click"))),
			Setup("A question is moved up",ArrangeQuestions,x => Show(x,new FormQuestionDefs(),form => {
				GridOD gridOD=Get<GridOD>(form,"gridMain");
				gridOD.SetSelected(gridOD.ListGridRows.Count-1,true);
				Press(form,"butUp_Click");
			})),
			Setup("A question that shares its place is moved up",x => {
				foreach(string description in new[] { "One","Two","Three" }) {
					QuestionDefs.Insert(new QuestionDef { Description=description,ItemOrder=950,QuestType=QuestionType.YesNoUnknown });
				}
			},x => {
				Show(x,new FormQuestionDefs(),form => {
					GridOD gridOD=Get<GridOD>(form,"gridMain");
					gridOD.SetSelected(gridOD.ListGridRows.Count-1,true);
					Press(form,"butUp_Click");
				});
				//Which of the three moves, the program leaves to the database, so their order is not compared here (row 35).
			}),
			Setup("An old question is changed",x => { },x => EditQuestion(x,form => SaveQuestion(form,"Do you clench your teeth?"))).On("questiondef"),
			Setup("A quick procedure button is added",x => { },x => EditQuickButton(x,new ProcButtonQuick { YPos=9,ItemOrder=1 },isNew:true,form => {
				Type(form,"textDescript","Example MO");
				Type(form,"textProcedureCode","D2392");
				Type(form,"textSurfaces","MO");
				Press(form,"butSave_Click");
			})),
			Setup("A quick procedure button is changed",ArrangeQuickButton,
				x => EditQuickButton(x,OpenPmsDentalBusiness.Crud.ProcButtonQuickCrud.SelectOne(x.Keys["procbuttonquick"]),isNew:false,form => {
				Type(form,"textSurfaces","DO");
				Press(form,"butSave_Click");
			})),
			Setup("A quick procedure button is deleted",ArrangeQuickButton,x => EditQuickButton(x,OpenPmsDentalBusiness.Crud.ProcButtonQuickCrud.SelectOne(x.Keys["procbuttonquick"]),isNew:false,
				form => Press(form,"butDelete_Click"))),
			MakeSetup("A favourite query is added",EnumPermType.UserQueryAdmin,x => { },x => EditQuery(x,new UserQuery { IsNew=true,IsPromptSetup=true },form => {
				Type(form,"textTitle","Example Query");
				Type(form,"textQuery","SELECT COUNT(*) FROM patient WHERE City='Salem' /* it's \\ an example */");
				Press(form,"butSave_Click");
			})),
			MakeSetup("A favourite query is changed",EnumPermType.UserQueryAdmin,ArrangeQuery,x => EditQuery(x,OpenPmsDentalBusiness.Crud.UserQueryCrud.SelectOne(x.Keys["userquery"]),form => {
				Type(form,"textTitle","Example Query Two");
				Press(form,"butSave_Click");
			})),
			MakeSetup("A favourite query is deleted",EnumPermType.UserQueryAdmin,ArrangeQuery,x => Show(x,new FormQueryFavorites(),form => {
				Set(form,"UserQueryCur",OpenPmsDentalBusiness.Crud.UserQueryCrud.SelectOne(x.Keys["userquery"]));
				Press(form,"butDelete_Click");
			})),
			MakeSetup("An old favourite query is changed",EnumPermType.UserQueryAdmin,x => { },x => EditQuery(x,OpenPmsDentalBusiness.Crud.UserQueryCrud.SelectOne(x.Keys["userquery"]),form => {
				Type(form,"textTitle","Example Query Two");
				Press(form,"butSave_Click");
			})).On("userquery"),
			#endregion Appointment fields, colours, questions, quick buttons, queries
			#region Definitions
			MakeSetup("A definition is added",EnumPermType.DefEdit,x => { },x => {
				x.Windows[nameof(FormDefEdit)]=form => {
					Type(form,"textName","Example Contacts");
					Press(form,"butSave_Click");
				};
				InDefinitions(x,DefCat.ContactCategories,form => Press(form,"butAdd_Click"));
			}),
			MakeSetup("A definition is renamed",EnumPermType.DefEdit,ArrangeDefinitions,x => EditDefinition(x,form => {
				Type(form,"textName","Example Contacts Renamed");
				Press(form,"butSave_Click");
			})),
			MakeSetup("A definition is hidden",EnumPermType.DefEdit,ArrangeDefinitions,x => InDefinitions(x,DefCat.ContactCategories,form => {
				SelectDefinition(x,form);
				Press(form,"butHide_Click");
			})),
			MakeSetup("A definition is deleted",EnumPermType.DefEdit,x => x.Keys["definition"]=NewDefinition(DefCat.SupplyCats,"Example Supplies",""),x => InDefinitions(x,DefCat.SupplyCats,form => {
				x.Windows[nameof(FormDefEdit)]=y => Press(y,"butDelete_Click");
				OpenDefinition(x,form);
			})),
			MakeSetup("A definition of a kind that is never deleted stays",EnumPermType.DefEdit,ArrangeDefinitions,x => EditDefinition(x,form => Press(form,"butDelete_Click"))).Idle("the window refuses it"),
			MakeSetup("A definition is moved up",EnumPermType.DefEdit,ArrangeDefinitions,MoveDefinition),
			MakeSetup("Definitions are sorted by the alphabet",EnumPermType.DefEdit,ArrangeDefinitions,x => InDefinitions(x,DefCat.ContactCategories,form => Press(form,"butAlphabetize_Click"))),
			MakeSetup("The default percentage of an adjustment type is changed",EnumPermType.DefEdit,x => x.Keys["definition"]=NewDefinition(DefCat.AdjTypes,"Example Discount","-"),
				x => InDefinitions(x,DefCat.AdjTypes,form => {
				x.Windows[nameof(FormDefEdit)]=y => {
					Type(y,"textDefaultPercent","12.5");
					Press(y,"butSave_Click");
				};
				OpenDefinition(x,form);
			})),
			MakeSetup("The usage of an image category is changed",EnumPermType.DefEdit,x => x.Keys["definition"]=NewDefinition(DefCat.ImageCats,"Example Images",""),x => InDefinitions(x,DefCat.ImageCats,form => {
				x.Windows[nameof(FormDefEditImages)]=y => {
					Get<OpenPmsDental.UI.CheckBox>(y,"checkChartModule").Checked=true;
					Press(y,"butSave_Click");
				};
				OpenDefinition(x,form);
			})),
			#endregion Definitions
		};

		public static readonly TrialRace[] Races=new[] {
			new TrialRace("Two change one contact",ArrangeContact,x => EditContact(x,form => {
				Type(form,"textNotes","Calls back in the afternoon.");
				Press(form,"butSave_Click");
			}),x => EditContact(x,form => {
				Type(form,"textFax","(503)555-0119");
				Press(form,"butSave_Click");
			}),x => {
				Contact contact=OpenPmsDentalBusiness.Crud.ContactCrud.SelectOne(x.Keys["contact"]);
				x.Say("Contact",contact.Notes+", "+contact.Fax);
			}) { Permission=EnumPermType.None },
			new TrialRace("A definition is moved while another is deleted",x => {
				x.Keys["other_definition"]=NewDefinition(DefCat.SupplyCats,"Zebra Supplies","");
				x.Keys["definition"]=NewDefinition(DefCat.SupplyCats,"Example Supplies","");
				//The two are the last ones, so there is always one above to move past, whether the other is there still or not.
				DataCore.NonQ("UPDATE definition SET ItemOrder=ItemOrder+2000 WHERE DefNum="+POut.Long(x.Keys["other_definition"]));
				DataCore.NonQ("UPDATE definition SET ItemOrder=ItemOrder+3000 WHERE DefNum="+POut.Long(x.Keys["definition"]));
				foreach(Def def in OpenPmsDentalBusiness.Crud.DefCrud.SelectMany("SELECT * FROM definition WHERE Category="+POut.Int((int)DefCat.SupplyCats))) {
					x.Keys[ORDER_BEFORE+def.DefNum.ToString(CultureInfo.InvariantCulture)]=def.ItemOrder;
				}
				Defs.RefreshCache();
			},x => InDefinitions(x,DefCat.SupplyCats,form => {
				SelectDefinition(x,form);
				Press(form,"butUp_Click");
			}),x => {
				x.Keys["definition"]=x.Keys["other_definition"];
				x.Windows[nameof(FormDefEdit)]=y => Press(y,"butDelete_Click");
				InDefinitions(x,DefCat.SupplyCats,form => OpenDefinition(x,form));
			},x => {
				x.Say("Order",string.Join(", ",OpenPmsDentalBusiness.Crud.DefCrud.SelectMany("SELECT * FROM definition WHERE Category="+POut.Int((int)DefCat.SupplyCats)
					+" ORDER BY ItemOrder,ItemName").Select(y => y.ItemOrder+" "+y.ItemName)));
				//Said above. The next round finds the list as this one did.
				DataCore.NonQ("DELETE FROM definition WHERE DefNum IN ("+POut.Long(x.Keys["definition"])+","+POut.Long(x.Keys["other_definition"])+")");
				foreach(KeyValuePair<string,long> keyValuePair in x.Keys.Where(y => y.Key.StartsWith(ORDER_BEFORE,StringComparison.Ordinal))) {
					DataCore.NonQ("UPDATE definition SET ItemOrder="+POut.Long(keyValuePair.Value)+" WHERE DefNum="+keyValuePair.Key.Substring(ORDER_BEFORE.Length));
				}
			}) { User=TrialUser.Administrator,Permission=EnumPermType.DefEdit },
		};

		#region Rows
		private const string ORDER_BEFORE="order before of ";

		internal static TrialAction Setup(string name,Action<TrialContext> arrange,Action<TrialContext> act) {
			return MakeSetup(name,EnumPermType.Setup,arrange,act);
		}

		private static long NewZipCode() {
			long zipCodeNum=ZipCodes.Insert(new ZipCode { ZipCodeDigits="97398",City="Exampleton",State="OR" });
			ZipCodes.RefreshCache();
			return zipCodeNum;
		}

		///<summary>One county of each name: the program renames and deletes by the name.</summary>
		private static void ArrangeCounty(TrialContext trialContext) {
			DataCore.NonQ("DELETE FROM county WHERE CountyName LIKE 'Example County%'");
			Counties.Insert(new County { CountyName="Example County",CountyCode="EX" });
		}

		private static void ArrangeSite(TrialContext trialContext) {
			trialContext.Keys["site"]=Sites.Insert(new Site { Description="Example School",Note="",Address="",Address2="",City="",State="",Zip="" });
			Sites.RefreshCache();
		}

		private static void ArrangeContact(TrialContext trialContext) {
			trialContext.Keys["contact"]=Contacts.Insert(new Contact { LName="Exampleton",FName="Sam",WkPhone="(503)555-0111",Fax="",Notes="",
				Category=Defs.GetDefsForCategory(DefCat.ContactCategories,true)[0].DefNum });
		}

		private static void ArrangeLetter(TrialContext trialContext) {
			trialContext.Keys["letter"]=Letters.Insert(new Letter { Description="Example Letter",BodyText="Dear patient,\r\n" });
			Letters.RefreshCache();
		}

		private static void ArrangeWord(TrialContext trialContext) {
			trialContext.Keys["dictcustom"]=DictCustoms.Insert(new DictCustom { WordText="exampledont" });
			DictCustoms.RefreshCache();
		}

		private static void ArrangePharmacy(TrialContext trialContext) {
			trialContext.Keys["pharmacy"]=Pharmacies.Insert(new Pharmacy { StoreName="Example Pharmacy",Phone="(503)555-0121",Fax="",Address="",Address2="",City="",State="",Zip="",Note="",PharmID="" });
			PharmClinics.Insert(new PharmClinic { PharmacyNum=trialContext.Keys["pharmacy"],ClinicNum=Rows.CLINIC });
			Pharmacies.RefreshCache();
		}

		private static void ArrangeEquipment(TrialContext trialContext) {
			trialContext.Keys["equipment"]=Equipments.Insert(new Equipment { Description="Example Compressor",SerialNumber="EX-2",ModelYear="26",DatePurchased=DateTime.Today.AddDays(-DAYS_EQUIPMENT),
				DateEntry=DateTime.Today.AddDays(-DAYS_EQUIPMENT),PurchaseCost=1200,MarketValue=800,Location="",Status="" });
		}

		private static void ArrangeCertCategory(TrialContext trialContext) {
			trialContext.Keys["category"]=NewDefinition(DefCat.CertificationCategories,"Example Category","");
		}

		private static void ArrangeCert(TrialContext trialContext) {
			ArrangeCertCategory(trialContext);
			Certs.Insert(new Cert { Description="A First Example",WikiPageLink="",ItemOrder=0,CertCategoryNum=trialContext.Keys["category"] });
			Cert cert=new Cert { Description="Example Certification",WikiPageLink="",ItemOrder=1,CertCategoryNum=trialContext.Keys["category"] };
			Certs.Insert(cert);
			trialContext.Keys["cert"]=cert.CertNum;
			trialContext.Keys["employee"]=Employees.GetDeepCopy(true)[0].EmployeeNum;
		}

		private static void ArrangeCertEmployee(TrialContext trialContext) {
			ArrangeCert(trialContext);
			CertEmployees.Insert(new CertEmployee { CertNum=trialContext.Keys["cert"],EmployeeNum=trialContext.Keys["employee"],DateCompleted=DateTime.Today.AddYears(-1),Note="" });
		}

		private static void ArrangeApptFields(TrialContext trialContext) {
			DataCore.NonQ("DELETE FROM apptfielddef WHERE FieldName IN ('A First Example','Example Field','Example Field Renamed')");//an earlier action's: the names are unique
			ApptFieldDefs.RefreshCache();
			ApptFieldDefs.Insert(new ApptFieldDef { FieldName="A First Example",FieldType=ApptFieldType.Text,PickList="",ItemOrder=0 });
			trialContext.Keys["apptfielddef"]=ApptFieldDefs.Insert(new ApptFieldDef { FieldName="Example Field",FieldType=ApptFieldType.Text,PickList="",ItemOrder=1 });
			ApptFieldDefs.RefreshCache();
		}

		private static void ArrangeColor(TrialContext trialContext) {
			trialContext.Keys["procapptcolor"]=ProcApptColors.Insert(new ProcApptColor { CodeRange="D1110",ColorText=System.Drawing.Color.Red });
			ProcApptColors.RefreshCache();
		}

		private static void ArrangeQuestions(TrialContext trialContext) {
			QuestionDefs.Insert(new QuestionDef { Description="A first question?",ItemOrder=900,QuestType=QuestionType.YesNoUnknown });
			trialContext.Keys["questiondef"]=QuestionDefs.Insert(new QuestionDef { Description="Do you smoke?",ItemOrder=901,QuestType=QuestionType.YesNoUnknown });
		}

		private static void ArrangeQuickButton(TrialContext trialContext) {
			trialContext.Keys["procbuttonquick"]=ProcButtonQuicks.Insert(new ProcButtonQuick { Description="Example MO",CodeValue="D2392",Surf="MO",YPos=9,ItemOrder=2 });
		}

		private static void ArrangeQuery(TrialContext trialContext) {
			trialContext.Keys["userquery"]=UserQueries.Insert(new UserQuery { Description="Example Query",FileName="",QueryText="SELECT 1" });
			UserQueries.RefreshCache();
		}

		internal static long NewDefinition(DefCat defCat,string name,string value) {
			long defNum=UnitTestsCore.DefT.CreateDefinition(defCat,name,value).DefNum;
			Defs.RefreshCache();
			return defNum;
		}

		///<summary>Two of a list that nothing uses.</summary>
		private static void ArrangeDefinitions(TrialContext trialContext) {
			trialContext.Keys["other_definition"]=NewDefinition(DefCat.ContactCategories,"Zebra Contacts","");
			trialContext.Keys["definition"]=NewDefinition(DefCat.ContactCategories,"Example Contacts","");
		}
		#endregion Rows

		#region What staff do
		internal static void InWpf(TrialContext trialContext,FrmODBase frmODBase,Action<Form> action) {
			trialContext.Windows[frmODBase.GetType().Name]=action;
			trialContext.Say("Closed with",frmODBase.ShowDialog());
		}

		private static WpfControls.UI.GridClickEventArgs ClickWpf(int row) {
			return new WpfControls.UI.GridClickEventArgs(0,row,System.Windows.Input.MouseButton.Left);
		}

		private static void EditZipCode(TrialContext trialContext) {
			trialContext.Windows[nameof(FrmZipCodeEdit)]=form => {
				Type(form,"textZip","97397");
				Type(form,"textCity","Exampleton West");
				Type(form,"textState","OR");
				Press(form,"butSave_Click");
			};
			InWpf(trialContext,new FrmZipCodes(),form => {//the list tells the other computers as it closes
				int row=Get<List<ZipCode>>(form,"_listZipCodes").FindIndex(x => x.ZipCodeNum==trialContext.Keys["zipcode"]);
				Get<WpfControls.UI.Grid>(form,"gridZipCode").SetSelected(row,true);
				Press(form,"gridZipCode_CellDoubleClick",form,ClickWpf(row));
			});
		}

		private static void EditState(TrialContext trialContext,Action<Form> action) {
			trialContext.Windows[nameof(FormStateAbbrEdit)]=action;
			Show(trialContext,new FormStateAbbrs(),form => {
				Get<GridOD>(form,"gridMain").SetSelected(0,true);
				Press(form,"gridMain_CellDoubleClick",form,Click(0,0));
			});
		}

		private static void InCounties(TrialContext trialContext,Action<Form> action) {
			Show(trialContext,new FormCounties(),form => {
				Get<OpenPmsDental.UI.ListBox>(form,"listCounties").SelectedIndex=Get<IEnumerable<County>>(form,"_listCounties").ToList().FindIndex(x => x.CountyName=="Example County");
				action(form);
			});
		}

		private static void EditSite(TrialContext trialContext,Action<Form> action) {
			trialContext.Windows[nameof(FrmSiteEdit)]=action;
			InWpf(trialContext,new FrmSites(),form => Press(form,"gridMain_CellDoubleClick",form,
				ClickWpf(Get<List<Site>>(form,"_listSites").FindIndex(x => x.SiteNum==trialContext.Keys["site"]))));
		}

		private static void EditContact(TrialContext trialContext,Action<Form> action) {
			Show(trialContext,new FormContactEdit { ContactCur=OpenPmsDentalBusiness.Crud.ContactCrud.SelectOne(trialContext.Keys["contact"]) },action);
		}

		private static void SaveLetter(Form form,string description) {
			Type(form,"textDescription",description);
			Type(form,"textBody","Dear patient,\r\nThank you for your \"visit\".");
			Press(form,"butSave_Click");
		}

		private static void InLetters(TrialContext trialContext,Action<Form> action) {
			Show(trialContext,new FormLetters(),form => {
				OpenPmsDental.UI.ListBox listBox=Get<OpenPmsDental.UI.ListBox>(form,"listLetters");
				listBox.SelectedIndex=listBox.Items.GetAll<Letter>().FindIndex(x => x.LetterNum==trialContext.Keys["letter"]);
				action(form);
			});
		}

		private static void InWords(TrialContext trialContext,Action<Form,int> action) {
			Show(trialContext,new FormSpellCheck(),form => {
				int row=Get<List<DictCustom>>(form,"_listDictCustoms").FindIndex(x => x.DictCustomNum==trialContext.Keys["dictcustom"]);
				Get<GridOD>(form,"gridMain").SetSelected(row,true);
				action(form,row);
			});
		}

		private static void EditPharmacy(TrialContext trialContext,Action<Form> action) {
			trialContext.Windows[nameof(FormPharmacyEdit)]=action;
			Show(trialContext,new FormPharmacies(),form => Press(form,"gridMain_CellDoubleClick",form,
				Click(0,Get<List<Pharmacy>>(form,"_listPharmacies").FindIndex(x => x.PharmacyNum==trialContext.Keys["pharmacy"]))));
		}

		private static void EditEquipment(TrialContext trialContext,Action<Form> action) {
			Show(trialContext,new FormEquipmentEdit { EquipmentCur=OpenPmsDentalBusiness.Crud.EquipmentCrud.SelectOne(trialContext.Keys["equipment"]) },action);
		}

		private static void InCertSetup(TrialContext trialContext,Action<Form> action) {
			Show(trialContext,new FormCertificationSetup(),form => {
				OpenPmsDental.UI.ListBox listBox=Get<OpenPmsDental.UI.ListBox>(form,"listBoxCategories");
				listBox.SelectedIndex=listBox.Items.GetAll<Def>().FindIndex(x => x.DefNum==trialContext.Keys["category"]);
				Press(form,"listBoxCategories_SelectionChangeCommitted");
				action(form);
			});
		}

		private static void EditCert(TrialContext trialContext,Action<Form> action) {
			trialContext.Windows[nameof(FormCertificationEdit)]=action;
			InCertSetup(trialContext,form => Press(form,"gridMain_CellDoubleClick",form,Click(0,1)));
		}

		private static void EditCertEmployee(TrialContext trialContext,CertEmployee certEmployee,Action<Form> action) {
			Show(trialContext,new FormCertEmployee { Employee=Employees.GetEmp(trialContext.Keys["employee"]),Cert=Certs.GetOne(trialContext.Keys["cert"]),CertEmployee=certEmployee },action);
		}

		private static void InApptFields(TrialContext trialContext,Action<Form> action) {
			Show(trialContext,new FormApptFieldDefs(),form => {
				Get<OpenPmsDental.UI.ListBox>(form,"listMain").SelectedIndex=
					Get<List<ApptFieldDef>>(form,"_listApptFieldDefs").FindIndex(x => x.ApptFieldDefNum==trialContext.Keys["apptfielddef"]);
				action(form);
			});
		}

		private static void EditColor(TrialContext trialContext,Action<Form> action) {
			Show(trialContext,new FormProcApptColorEdit { ProcApptColorCur=OpenPmsDentalBusiness.Crud.ProcApptColorCrud.SelectOne(trialContext.Keys["procapptcolor"]) },action);
		}

		private static void EditQuestion(TrialContext trialContext,Action<Form> action) {
			Show(trialContext,new FormQuestionDefEdit(OpenPmsDentalBusiness.Crud.QuestionDefCrud.SelectOne(trialContext.Keys["questiondef"])),action);
		}

		private static void SaveQuestion(Form form,string question) {
			Type(form,"textQuestion",question);
			Press(form,"butSave_Click");
		}

		private static void EditQuickButton(TrialContext trialContext,ProcButtonQuick procButtonQuick,bool isNew,Action<Form> action) {
			Show(trialContext,new FormProcButtonQuickEdit { ProcButtonQuickCur=procButtonQuick,IsNew=isNew },action);
		}

		private static void EditQuery(TrialContext trialContext,UserQuery userQuery,Action<Form> action) {
			Show(trialContext,new FormQueryEdit { UserQueryCur=userQuery },action);
		}

		private static void InDefinitions(TrialContext trialContext,DefCat defCat,Action<Form> action) {
			Show(trialContext,new FormDefinitions(defCat),action);
		}

		private static void SelectDefinition(TrialContext trialContext,Form form) {
			SelectRows(form,"gridDefs",x => ((Def)x).DefNum==trialContext.Keys["definition"]);
		}

		private static void OpenDefinition(TrialContext trialContext,Form form) {
			SelectDefinition(trialContext,form);
			Press(form,"gridDefs_CellDoubleClick",form,Click(0,Get<GridOD>(form,"gridDefs").GetSelectedIndex()));
		}

		private static void EditDefinition(TrialContext trialContext,Action<Form> action) {
			trialContext.Windows[nameof(FormDefEdit)]=action;
			InDefinitions(trialContext,DefCat.ContactCategories,form => OpenDefinition(trialContext,form));
		}

		private static void MoveDefinition(TrialContext trialContext) {
			InDefinitions(trialContext,DefCat.ContactCategories,form => {
				SelectDefinition(trialContext,form);
				Press(form,"butUp_Click");
			});
		}
		#endregion What staff do
	}
}
