// The gallery of HELD-CLAIMS (docs/specs/held-claims.md, section 5): Insurance Claims' toolbar with Held Claims, Clearinghouses with Payers, and
// the two new windows, as FitGallery draws them. FitGallery runs no Load and has no database, so the state is filled here, only when
// OPMS_UI_HELD_GALLERY_STATE is set: "before" draws the toolbar and Clearinghouses as they were (no API address) and the new windows empty;
// "after" with an API address and fictional rows (Example names, EX claim numbers); CH-MAIL (docs/specs/clearinghouse-followups.md, section 4):
// "mail" draws Claims to Send showing To mail with fictional mailings; CH-PAYERS (section 5): "payer-api" draws Edit Payer with a payer the API
// made, "payer-added" with one the practice added (fax and mail); "mail" also draws Print Preview with a synthetic packet in the browser's PDF
// viewer (ClaimsToSendGallery.ShowPdfPicture). PAYERS-ONE (docs/specs/consistency-fixes.md, section 5): the payers' Medicaid value from
// fictional electid rows (EX200 Medicaid), in Clearinghouse Payers' column and Edit Payer's box. CH-PAYERCARRIER (section 2): Edit Payer's
// address and tax ID from fictional carriers (MakeCarriers): "payer-api" one carrier, "payer-carriers" three (one printed in the office, one
// with another payer's electronic ID, two tax IDs), "payer-added" a payer with no carrier, typed. F2b: the payers carry the API's values in use
// (AddressInUse, TaxIdInUse, the carrier each comes from, whether the carriers differ) as the service gives them; "payer-unsaved" a carrier
// chosen and not saved yet (shown after Save), "payer-older-api" an API before spec 9b81d96 (no AddressInUse). Nothing is shown; no database.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.Reflection;
using System.Windows.Forms;
using CodeBase;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Eclaims;

namespace UiRefreshTests {
	///<summary>The gallery's preparation of the held-claims windows (FitGallery, after its sample content).</summary>
	public static class HeldClaimsGallery {
		public const string VARIABLE_STATE="OPMS_UI_HELD_GALLERY_STATE";
		public const string WINDOW_CLAIMS_SEND="OpenPmsDental.FormClaimsSend";
		public const string WINDOW_CLEARINGHOUSES="OpenPmsDental.FormClearinghouses";
		public const string WINDOW_HELD="OpenPmsDental.FormClaimsHeld";
		public const string WINDOW_PAYERS="OpenPmsDental.FormClearinghousePayers";
		public const string WINDOW_PAYER_EDIT="OpenPmsDental.FormClearinghousePayerEdit";
		public const string WINDOW_PDF_PREVIEW="OpenPmsDental.FormPdfPreview";
		private const BindingFlags FLAGS=BindingFlags.Instance|BindingFlags.NonPublic|BindingFlags.Public;

		public static void Prepare(Control root,string window) {
			string state=Environment.GetEnvironmentVariable(VARIABLE_STATE)??"";
			if(state!="before" && state!="after" && state!="mail" && state!="payer-api" && state!="payer-added" && state!="payer-carriers"
				&& state!="payer-unsaved" && state!="payer-older-api")
			{
				return;
			}
			bool isAfter=state=="after" || state=="mail";
			Form? form=root as Form ?? root.FindForm();
			if(form==null) {
				return;
			}
			switch(window) {
				case WINDOW_CLAIMS_SEND:
					Set(form,"_isClaimsToSendShown",isAfter);
					Call(form,"LayoutToolBars");
					break;
				case WINDOW_CLEARINGHOUSES:
					if(isAfter) {
						Call(form,"MakeButPayers");
						//Made after FitGallery's 150% font pass: it takes Add's font, as LayoutManager gives it on screen.
						form.Controls.Find("butPayers",true)[0].Font=((Control)Get(form,"butAdd")).Font;
					}
					break;
				case WINDOW_HELD:
					//The constructor's texts, which FitGallery's sample content replaces: Show's three states, the labels' choices and the line over the grid.
					OpenPmsDental.UI.ComboBox comboShow=(OpenPmsDental.UI.ComboBox)Get(form,"comboShow");
					comboShow.Items.Clear();
					comboShow.Items.Add("Held");
					comboShow.Items.Add("To mail");
					comboShow.Items.Add("Failed");
					comboShow.SelectedIndex=state=="mail" ? 1 : 0;
					OpenPmsDental.UI.ComboBox comboLabels=(OpenPmsDental.UI.ComboBox)Get(form,"comboLabels");
					comboLabels.Items.Clear();
					comboLabels.Items.Add("With each packet");
					comboLabels.Items.Add("On a label sheet");
					comboLabels.Items.Add("None");
					comboLabels.SelectedIndex=0;
					//The box's text at the body font at the scale, as LayoutManager scales it on a 150% screen (as ChApiGallery).
					string textScale=Environment.GetEnvironmentVariable(FitGallery.VARIABLE_SCALE)??"";
					if(textScale.Trim()!="") {
						float scale=float.Parse(textScale.Trim(),CultureInfo.InvariantCulture);
						comboShow.Font=new Font(UiTheme.FontBody.FontFamily,UiTheme.FontBody.Size*scale,UiTheme.FontBody.Style);
						comboLabels.Font=new Font(UiTheme.FontBody.FontFamily,UiTheme.FontBody.Size*scale,UiTheme.FontBody.Style);
					}
					Call(form,"FillInfo");
					if(state=="mail") {
						//CH-MAIL: To mail with fictional mailings, the first one selected as staff would before Print or View.
						Call(form,"FillMailingGrid",MakeMailingRows());
						((OpenPmsDental.UI.GridOD)Get(form,"gridMain")).SetSelected(0,true);
						break;
					}
					Call(form,"FillGrid",isAfter ? MakeHeldRows() : new List<HeldClaimRow>());
					if(isAfter) {
						//HELD-FAX: the first claim's payer takes faxes; selected, as staff would, so Send by Fax shows enabled.
						OpenPmsDental.UI.GridOD gridMain=(OpenPmsDental.UI.GridOD)Get(form,"gridMain");
						gridMain.SetSelected(0,true);
						Call(form,"SetFaxButton");
					}
					break;
				case WINDOW_PAYER_EDIT:
					//CH-PAYERS: a fictional payer, its carriers' names and address given here (no database).
					//CH-PAYERCARRIER: the carriers themselves (address, tax ID, electronic ID, Send Electronically), from which the address and tax ID
					//rows and the lines under Carriers are made.
					Set(form,"_funcCarrierName",new Func<long,string>(x => MakeCarriers().Find(y => y.CarrierNum==x)?.CarrierName??""));
					Set(form,"_funcCarriers",new Func<List<long>,List<Carrier>>(x => MakeCarriers().FindAll(y => x.Contains(y.CarrierNum))));
					Set(form,"_funcElectIds",new Func<List<ElectID>>(MakeElectIds));//PAYERS-ONE
					if(state=="payer-api" || state=="payer-added" || state=="payer-carriers" || state=="payer-unsaved" || state=="payer-older-api") {
						Set(form,"<PayerNum>k__BackingField",state=="payer-added" ? 3L : 1L);
						ClearinghousePayer clearinghousePayer=state=="payer-added" ? MakeAddedPayer() : MakeApiPayer();
						if(state=="payer-carriers") {
							clearinghousePayer.CarrierNums=new List<long> { 51,52,54 };//one printed in the office, one with another payer's ID
							clearinghousePayer.AddressesDiffer=true;//as the API says: PO Box 0100, 0200 and 0400
							clearinghousePayer.TaxIdsDiffer=true;//00-0000005 and 00-0000006
						}
						if(state=="payer-older-api") {
							//F2b: a service before spec 9b81d96: no feature CarrierValuesInUse; AddressFrom and TaxIdInUse, no AddressInUse.
							Set(form,"_isInUseNotServed",true);
							clearinghousePayer.AddressInUse=null;
							clearinghousePayer.AddressCarrierNum=null;
							clearinghousePayer.TaxIdCarrierNum=null;
							clearinghousePayer.AddressesDiffer=null;
							clearinghousePayer.TaxIdsDiffer=null;
						}
						Call(form,"SetPayer",clearinghousePayer,"\"p1-1\"");
						if(state=="payer-unsaved") {
							Call(form,"FillCarriers",new List<long> { 51,52,54 });//as Carriers... does: two carriers chosen, not saved
						}
					}
					else {
						form.Text="Add Payer";//PayerNum 0: a new payer
						Call(form,"FillFields",OpenPmsApiPayers.MakeNew());
					}
					break;
				case WINDOW_PDF_PREVIEW:
					if(state=="mail") {
						ClaimsToSendGallery.ShowPdfPicture(form);
					}
					break;
				case WINDOW_PAYERS:
					((Control)Get(form,"labelSetting")).Text=OpenPmsApiClaimsToSend.MessageSettingLine;
					Set(form,"_funcElectIds",new Func<List<ElectID>>(MakeElectIds));//PAYERS-ONE
					Call(form,"FillGrid",isAfter ? MakePayerRows() : new List<ClearinghousePayerRow>());
					break;
			}
		}

		private static List<HeldClaimRow> MakeHeldRows() {
			DateTime dateTime=new DateTime(2026,12,6,9,15,0);
			return new List<HeldClaimRow> {
				new HeldClaimRow { DeliveryNum=3,DateCreated=dateTime,PatientName="Example, Avery",CarrierName="Example Dental Plan",ClaimIdentifier="EX1003",
					How="Electronic",State="Held",IsHeld=true,HasFax=true,IsFaxOk=true },
				new HeldClaimRow { DeliveryNum=2,DateCreated=dateTime.AddMinutes(-40),PatientName="Sample, Jordan",CarrierName="Example Dental Plan",
					ClaimIdentifier="EX1002",How="Electronic, Mail",State="Held",IsHeld=true },
				new HeldClaimRow { DeliveryNum=1,DateCreated=dateTime.AddDays(-1),PatientName="Test, Riley",CarrierName="Example Mutual",
					ClaimIdentifier="EX1001",How="Electronic",State="Held",IsHeld=true },
			};
		}

		///<summary>CH-MAIL: fictional mailings, oldest first as the API lists them.</summary>
		private static List<MailingRow> MakeMailingRows() {
			DateTime dateTime=new DateTime(2026,12,8,16,40,0);
			return new List<MailingRow> {
				new MailingRow { MailingNum=1,DateCreated=dateTime,PatientName="Sample, Jordan",CarrierName="Example Dental Plan",ClaimIdentifier="EX1002",
					Packet="Claim form, images, label; 4 pages",State="Waiting" },
				new MailingRow { MailingNum=2,DateCreated=dateTime.AddHours(17),PatientName="Test, Riley",CarrierName="Sample Benefits",ClaimIdentifier="EX1004",
					Packet="Claim form, label; 2 pages",State="Waiting" },
				new MailingRow { MailingNum=3,DateCreated=dateTime.AddHours(18),PatientName="Example, Casey",CarrierName="Example Mutual",ClaimIdentifier="EX1005",
					Packet="Cover letter, images, label; 3 pages",State="Printed" },
			};
		}

		///<summary>CH-PAYERS: a payer the API made (electronic, its carrier's address for mail); F2b: with the API's values in use, carrier 51's.
		///</summary>
		private static ClearinghousePayer MakeApiPayer() {
			ClearinghouseAddress address=new ClearinghouseAddress { Name="Example Dental Plan",Address="PO Box 0100",City="Springfield",State="ST",Zip="00010" };
			ClearinghousePayer clearinghousePayer=new ClearinghousePayer { PayerNum=1,Name="Example Dental Plan",PayerIds=new List<string> { "EX001","EX002" },
				CarrierNums=new List<long> { 51 },ElectronicClaims="Held",IsPracticeAdded=false,AddressFrom="Carrier",AddressInUse=address,AddressCarrierNum=51,
				AddressesDiffer=false,TaxIdFrom="Carrier",TaxIdInUse="000000005",TaxIdCarrierNum=51,TaxIdsDiffer=false };
			clearinghousePayer.Channels.Add(new ClearinghousePayerChannel { Channel="Electronic",State="Ok",Transactions=new List<string> { "Claims837" } });
			clearinghousePayer.Channels.Add(new ClearinghousePayerChannel { Channel="Mail",State="Ok",Transactions=new List<string> { "Claims837" },
				Address=address });
			return clearinghousePayer;
		}

		///<summary>CH-PAYERCARRIER: fictional carriers: 51 and 52 of Example Dental Plan (52 printed in the office, a second tax ID), 54 with another
		///payer's electronic ID.</summary>
		public static List<Carrier> MakeCarriers() {
			return new List<Carrier> {
				new Carrier { CarrierNum=51,CarrierName="Example Dental Plan",Address="PO Box 0100",Address2="",City="Springfield",State="ST",Zip="00010",
					TIN="000000005",ElectID="EX001",NoSendElect=NoSendElectType.SendElect },
				new Carrier { CarrierNum=52,CarrierName="Example Dental Plan PPO",Address="PO Box 0200",Address2="",City="Springfield",State="ST",Zip="00010",
					TIN="000000006",ElectID="EX002",NoSendElect=NoSendElectType.NoSendElect },
				new Carrier { CarrierNum=54,CarrierName="Example Mutual",Address="PO Box 0400",Address2="",City="Springfield",State="ST",Zip="00010",
					TIN="",ElectID="EX100",NoSendElect=NoSendElectType.SendElect },
			};
		}

		///<summary>CH-PAYERS: a payer the practice added, reached by fax and mail at its own address; CH-PAYERCARRIER: with no carrier (a payer with
		///carriers takes their address and tax ID).</summary>
		private static ClearinghousePayer MakeAddedPayer() {
			ClearinghousePayer clearinghousePayer=new ClearinghousePayer { PayerNum=3,Name="Sample Benefits",PayerIds=new List<string> { "EX200" },
				CarrierNums=new List<long>(),ElectronicClaims="Held",IsPracticeAdded=true,TaxId="000000001",Notes="Claims by fax; images by mail.",
				ChannelOrder=new List<string> { "Fax","Mail","Electronic" } };
			ClearinghouseAddress address=new ClearinghouseAddress { Name="Sample Benefits",Address="100 Example Way",Address2="Claims Department",
				City="Example City",State="EX",Zip="00020-0001" };
			clearinghousePayer.Channels.Add(new ClearinghousePayerChannel { Channel="Fax",State="Ok",FaxNumber="+15550100123",
				Transactions=new List<string> { "Claims837","Attachments" } });
			clearinghousePayer.Channels.Add(new ClearinghousePayerChannel { Channel="Mail",State="Ok",Transactions=new List<string> { "Claims837" },
				Address=address });
			//F2b: the API's values in use for a payer with no carriers: its own.
			clearinghousePayer.AddressFrom="Payer";
			clearinghousePayer.AddressInUse=address;
			clearinghousePayer.AddressesDiffer=false;
			clearinghousePayer.TaxIdFrom="Payer";
			clearinghousePayer.TaxIdInUse="000000001";
			clearinghousePayer.TaxIdsDiffer=false;
			return clearinghousePayer;
		}

		public static List<ClearinghousePayerRow> MakePayerRows() {
			return new List<ClearinghousePayerRow> {
				new ClearinghousePayerRow { PayerNum=1,Name="Example Dental Plan",PayerIds="EX001, EX002",ListPayerIds=new List<string> { "EX001","EX002" },
					Carriers="Example Dental Plan",Channels="Electronic (Ok), Mail (Ok)",IsSettingUsed=true,IsAutomatic=false },
				new ClearinghousePayerRow { PayerNum=2,Name="Example Mutual",PayerIds="EX100",ListPayerIds=new List<string> { "EX100" },Carriers="Example Mutual",
					Channels="Electronic (Ok), Mail (Ok)",IsSettingUsed=true,IsAutomatic=true },
				new ClearinghousePayerRow { PayerNum=3,Name="Sample Benefits",PayerIds="EX200",ListPayerIds=new List<string> { "EX200" },Carriers="Sample Benefits",
					Channels="Mail (Ok)" },
			};
		}

		///<summary>PAYERS-ONE: the program's fictional electid rows: Sample Benefits' EX200 is a Medicaid payer ID.</summary>
		public static List<ElectID> MakeElectIds() {
			return new List<ElectID> {
				new ElectID { PayorID="EX200",CarrierName="Sample Benefits",IsMedicaid=true,ProviderTypes="",Comments="",CommBridge=EclaimsCommBridge.OpenPmsApi,
					Attributes="" },
			};
		}

		private static object Get(Form form,string name) {
			FieldInfo fieldInfo=form.GetType().GetField(name,FLAGS) ?? throw new MissingFieldException(form.GetType().Name,name);
			return fieldInfo.GetValue(form) ?? throw new InvalidOperationException(name+" is null.");
		}

		private static void Set(Form form,string name,object value) {
			FieldInfo fieldInfo=form.GetType().GetField(name,FLAGS) ?? throw new MissingFieldException(form.GetType().Name,name);
			fieldInfo.SetValue(form,value);
		}

		private static void Call(Form form,string name,params object[] arrayArgs) {
			MethodInfo methodInfo=form.GetType().GetMethod(name,FLAGS) ?? throw new MissingMethodException(form.GetType().Name,name);
			methodInfo.Invoke(form,arrayArgs);
		}
	}
}
