// CRM-2: the gallery's and the layout audit's text states (docs/specs/crm.md, 14.16): the Send a text band in the contact window in each state, the
// History's conversations, the Picture window, the patient's Communication window with texts by contact and by PatNum, and the Communication window
// opened where Open Dental's own patient text window opened (14.18, answer 5). Fictional people, 555-01xx numbers, synthetic pictures.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using OpenPmsDental;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.Comm;

namespace OpenPmsApi.Tests {
	public partial class CrmWindowGallery {
		private static bool IsTextState(string state) {
			return state.StartsWith("text",StringComparison.Ordinal) || state=="patient-comm-texts" || state=="patient-comm-nocontact-text"
				|| state=="patient-comm-entry";
		}

		///<summary>The CRM for the text states: every operation served; funcIsAuthorized for the permission states (Text Message View, Send).</summary>
		private static CrmUi CreateTextUi(Func<EnumPermType,bool>? funcIsAuthorized=null,bool isTwoLines=false) {
			HashSet<string> hashSetAll=new HashSet<string>(ApiOperations.All.Select(x => x.OperationId));
			CrmPermissions crmPermissions=new CrmPermissions(hashSetAll,funcIsAuthorized??(x => true));
			TimeZoneInfo timeZoneInfo=CommFormat.ResolveTimeZone("America/Los_Angeles",null);
			CrmSession crmSession=CrmSession.ForTests(crmPermissions,timeZoneInfo,7,() => throw new InvalidOperationException("The gallery reads nothing."));
			CrmUi crmUi=new CrmUi(crmSession);
			crmUi.IsPreview=true;
			crmUi.TimeProvider=new FixedTimeProvider();
			crmUi.ListUsers=new List<CrmUser> { new CrmUser(3,"alex"),new CrmUser(7,"jordan"),new CrmUser(9,"sam") };
			crmUi.FuncUserName=x => crmUi.ListUsers.FirstOrDefault(y => y.UserNum==x)?.Name??"";
			crmUi.FuncPatientName=x => x==501 ? "Robin Sample" : (x==601 ? "Casey Example" : "");
			crmUi.FuncNow=() => _now;
			crmUi.SetSettingsForPreview(Settings());
			List<CommLine> listLines=new List<CommLine> {
				new CommLine { LineNum=1,Name="Main line",PhoneNumber="+15555550100",CanCall=true,CanText=true,CanFax=false,IsDefaultForTexts=true,
					MaxPictureBytes=900000,State="Ok" } };
			if(isTwoLines) {
				listLines.Add(new CommLine { LineNum=2,Name="Second office",PhoneNumber="+15555550190",CanCall=true,CanText=true,CanFax=false,
					MaxPictureBytes=900000,State="Ok" });
			}
			List<WorkflowTemplate> listTemplates=new List<WorkflowTemplate> {
				new WorkflowTemplate { TemplateNum=1,Name="Running late",Channel="Text",Language="en",Body="Hi {PatientFirstName}, we are running 10 minutes late." },
				new WorkflowTemplate { TemplateNum=2,Name="Directions",Channel="Text",Language="en",Body="We are at 100 Example St, suite 2." },
			};
			crmUi.SetTextDataForPreview(listLines,CrmTextTemplates.ForTexts(listTemplates),null);
			crmUi.FuncSavePictureToChart=(patNum,defNum,arrayBytes,mediaType) => "";
			crmUi.ListImageCategories=new List<KeyValuePair<long,string>> { new KeyValuePair<long,string>(1,"Photos"),new KeyValuePair<long,string>(2,"Patient forms") };
			return crmUi;
		}

		private static CommText GalleryText(long textNum,string direction,string body,double minutesAgo,string state,string? sentBy="Staff",long? sentByUserNum=7) {
			return new CommText { TextNum=textNum,ContactNum=1,Direction=direction,Channel=body.Length>160 ? "Mms" : "Sms",Phone="+15555550101",Body=body,
				State=state,DateTime=_now.AddMinutes(-minutesAgo),SentBy=direction=="Outbound" ? sentBy : null,
				SentByUserNum=direction=="Outbound" && sentBy=="Staff" ? sentByUserNum : null,LineNum=1 };
		}

		private static CommTimelineEntry GalleryTextEntry(CommText commText) {
			return new CommTimelineEntry { Kind="Text",Resource="/comm/texts/"+commText.TextNum,Key=commText.TextNum,DateTime=commText.DateTime,
				Direction=commText.Direction,Summary=commText.Body };
		}

		///<summary>Two conversations around a call: in and out, staff and automatic, a STOP keyword and a START, Delivered, Not sent and Unknown, a picture
		///message, and a note on a text.</summary>
		private static (List<CommTimelineEntry> listEntries,List<CommText> listTexts) TextThread() {
			CommText commText1=GalleryText(41,"Outbound","This is a reminder of your visit on Tuesday at 9:00 AM. Reply C to confirm.",60*26,"Delivered","Workflow");
			commText1.Purpose="AppointmentReminder";
			commText1.DateTimeDelivered=commText1.DateTime.AddMinutes(1);
			CommText commText2=GalleryText(42,"Inbound","Can I move it to Saturday?",60*25+50,"Received");
			CommText commText3=GalleryText(43,"Outbound","Saturday 9 works. Here is the form to fill in before.",60*25+40,"Failed");
			commText3.ErrorCode="no_connection";
			CommText commText4=GalleryText(44,"Inbound","STOP",60*25+30,"Received");
			commText4.Keyword="Stop";
			CommText commText5=GalleryText(45,"Inbound","START. Sorry, wrong button. Here is my insurance card.",50,"Received");
			commText5.Keyword="Start";
			commText5.Channel="Mms";
			commText5.HasPicture=true;
			commText5.Media=new List<CommTextMediaItem> { new CommTextMediaItem { MediaIndex=1,ContentType="image/png",Bytes=48210 } };
			CommText commText6=GalleryText(46,"Outbound","Thanks, got it. See you Saturday at 9.",35,"Unknown");
			List<CommTimelineEntry> listEntries=new List<CommTimelineEntry> {
				GalleryTextEntry(commText6),GalleryTextEntry(commText5),
				new CommTimelineEntry { Kind="Call",Resource="/comm/calls/12",Key=12,DateTime=_now.AddHours(-3),Direction="Inbound",Summary="Missed call, 0:12" },
				GalleryTextEntry(commText4),GalleryTextEntry(commText3),GalleryTextEntry(commText2),GalleryTextEntry(commText1),
			};
			listEntries[1].Notes=new List<CommNote> { new CommNote { NoteNum=6,ContactNum=1,AuthorUserNum=3,Body="Card added to the chart.",
				DateTimeCreated=_now.AddMinutes(-40) } };
			return (listEntries,new List<CommText> { commText1,commText2,commText3,commText4,commText5,commText6 });
		}

		///<summary>A synthetic picture: a pale card with a few grey bars (an insurance card's look), as a PNG or a JPEG.</summary>
		private static byte[] GalleryPicture(int width,int height,bool isJpeg) {
			byte[] arrayPixels=new byte[width*height*3];
			for(int y=0;y<height;y++) {
				for(int x=0;x<width;x++) {
					int index=(y*width+x)*3;
					int bar=y/(height/8);
					bool isBar=bar%2==1 && x>width/10 && x<width*(bar%4==1 ? 7 : 5)/10;
					byte value=(byte)(isBar ? 150 : 236-(x*20/width));
					arrayPixels[index]=(byte)(value+8>255 ? 255 : value+8);
					arrayPixels[index+1]=value;
					arrayPixels[index+2]=value;
				}
			}
			BitmapSource bitmapSource=BitmapSource.Create(width,height,96,96,PixelFormats.Bgr24,null,arrayPixels,width*3);
			BitmapEncoder bitmapEncoder=isJpeg ? (BitmapEncoder)new JpegBitmapEncoder { QualityLevel=85 } : new PngBitmapEncoder();
			bitmapEncoder.Frames.Add(BitmapFrame.Create(bitmapSource));
			using MemoryStream memoryStream=new MemoryStream();
			bitmapEncoder.Save(memoryStream);
			return memoryStream.ToArray();
		}

		private static System.Windows.FrameworkElement CreateTextState(string state) {
			Func<EnumPermType,bool>? funcIsAuthorized=null;
			if(state=="text-noview") {
				funcIsAuthorized=x => x!=EnumPermType.TextMessageView;
			}
			else if(state=="text-nosend") {
				funcIsAuthorized=x => x!=EnumPermType.TextMessageSend;
			}
			CrmUi crmUi=CreateTextUi(funcIsAuthorized,isTwoLines:state=="text-from");
			if(state=="text-picture-window") {
				(List<CommTimelineEntry> _,List<CommText> listTextsPicture)=TextThread();
				FrmCrmTextPicture frmCrmTextPicture=new FrmCrmTextPicture(crmUi,listTextsPicture.Single(x => x.TextNum==45),601,GalleryPicture(640,400,isJpeg:false));
				RaiseLoad(frmCrmTextPicture);
				return frmCrmTextPicture;
			}
			if(state.StartsWith("patient-comm",StringComparison.Ordinal)) {
				return CreatePatientCommText(crmUi,state);
			}
			CommContact commContact=Contacts(true)[0];
			commContact.Email="alex.sample@example.com";
			commContact.OtherPhones=new List<string> { "+15555550109" };
			List<CommTimelineEntry> listEntries=Timeline();
			List<CommText> listTexts=new List<CommText> { GalleryText(8,"Outbound","Thanks for calling! Reply with a good time for a call back.",60*20,"Delivered") };
			listTexts[0].DateTimeDelivered=listTexts[0].DateTime.AddMinutes(1);
			if(state=="texts-thread" || state=="text-sent" || state=="texts-pending") {
				(listEntries,listTexts)=TextThread();
			}
			if(state=="texts-pending" || state=="text-sent") {
				//The text just sent: not yet on the timeline, shown by its time (14.6).
				listTexts.Add(GalleryText(47,"Outbound","We moved you to Saturday at 9:00 AM. Reply here with any questions.",0.3,state=="text-sent" ? "Sent" : "Sending"));
			}
			if(state=="text-noview") {
				//Without Text Message View the API leaves texts off the timeline (14.10).
				listEntries=listEntries.Where(x => x.Kind!="Text").ToList();
				listTexts=new List<CommText>();
			}
			if(state=="text-stop") {
				commContact.IsOptedOut=true;
			}
			if(state=="text-noconsent") {
				commContact.PatNum=501;
				commContact.LinkedHow="StaffLinked";
				commContact.Stage="ExistingPatient";
			}
			if(state=="text-api-down") {
				crmUi.Session.ApplyRefresh(false,null);
			}
			FrmCrmContact frmCrmContact=new FrmCrmContact(crmUi,commContact.ContactNum,new CommVersioned<CommContact>(commContact,"\"c1-v1\""),listEntries);
			RaiseLoad(frmCrmContact);
			frmCrmContact.ShowTexts(listTexts);
			CtrlCrmTextBox ctrlCrmTextBox=frmCrmContact.TextBand;
			CommSendCheck commSendCheckOk=new CommSendCheck { Allowed=true,RemainingToday=180 };
			string wordsShort="Hi Alex, your cleaning is on Tuesday at 9:00 AM. Reply here if you need to move it.";
			switch(state) {
				case "text-ready":
				case "text-templates":
				case "texts-thread":
				case "texts-pending":
				case "text-api-down":
				case "text-noview":
				case "text-nosend":
					ctrlCrmTextBox.ShowPreview(crmUi.Session.Permissions.CanCheckText ? commSendCheckOk : null,"","",null,false,"",false);
					break;
				case "text-typing":
				case "text-from":
					ctrlCrmTextBox.ShowPreview(commSendCheckOk,"",wordsShort,null,false,"",false);
					break;
				case "text-unicode":
					ctrlCrmTextBox.ShowPreview(commSendCheckOk,"","¿Podría confirmar su cita del martes a las 9? Gracias.",null,false,"",false);
					break;
				case "text-long":
					ctrlCrmTextBox.ShowPreview(commSendCheckOk,"",wordsShort+" Please bring your insurance card and a list of your medicines. Parking is behind the "
						+"building; the entrance is on the left.",null,false,"",false);
					break;
				case "text-toolong":
					ctrlCrmTextBox.ShowPreview(commSendCheckOk,"",string.Concat(Enumerable.Repeat(wordsShort+" ",26)),null,false,"",false);
					break;
				case "text-picture":
					ctrlCrmTextBox.ShowPreview(commSendCheckOk,"","Here is the form to fill in before your visit.",GalleryPicture(1200,800,isJpeg:true),false,"",false);
					break;
				case "text-picture-preparing":
					ctrlCrmTextBox.ShowPreview(commSendCheckOk,"","Here is the form to fill in before your visit.",null,true,"",false);
					break;
				case "text-quiet":
					ctrlCrmTextBox.ShowPreview(new CommSendCheck { Allowed=true,NeedsQuietHoursConfirmation=true,Code="quiet_hours",RemainingToday=180 },
						CrmQuietHoursForGallery(),wordsShort,null,false,"",false);
					break;
				case "text-stop":
					ctrlCrmTextBox.ShowPreview(new CommSendCheck { Allowed=false,Code="opted_out" },"","",null,false,"",false);
					frmCrmContact.ShowStopSince(_now.AddDays(-1));
					break;
				case "text-noconsent":
					ctrlCrmTextBox.ShowPreview(new CommSendCheck { Allowed=false,Code="no_text_consent" },"","",null,false,"",false);
					break;
				case "text-nottextable":
					ctrlCrmTextBox.ShowPreview(new CommSendCheck { Allowed=false,Code="not_textable" },"","",null,false,"",false);
					break;
				case "text-stopped":
					ctrlCrmTextBox.ShowPreview(new CommSendCheck { Allowed=false,Code="sending_disabled" },"","",null,false,"",false);
					break;
				case "text-testmode":
					ctrlCrmTextBox.ShowPreview(new CommSendCheck { Allowed=false,Code="not_on_test_allowlist" },"",wordsShort,null,false,"",false);
					break;
				case "text-limit":
					ctrlCrmTextBox.ShowPreview(new CommSendCheck { Allowed=false,Code="daily_limit",RemainingToday=0 },"",wordsShort,null,false,"",false);
					break;
				case "text-refused":
					ctrlCrmTextBox.ShowPreview(commSendCheckOk,"",wordsShort,null,false,
						"Not sent: the STOP list or the chart's Text OK cannot be checked right now. Try again in a few minutes.",true);
					break;
				case "text-sending":
					ctrlCrmTextBox.ShowPreview(commSendCheckOk,"",wordsShort,null,false,"Sending the text...",false,isSending:true);
					break;
				case "text-noanswer":
					ctrlCrmTextBox.ShowPreview(commSendCheckOk,"",wordsShort,null,false,CrmTextSendResult.MessageNoAnswer,true);
					break;
				case "text-sent":
					ctrlCrmTextBox.ShowPreview(new CommSendCheck { Allowed=true,RemainingToday=5 },"","",null,false,
						"Sent at "+CommFormat.TimeText(_now.AddSeconds(-18),crmUi.Session.TimeZone)+".",false);
					break;
				case "text-optout-box":
					ctrlCrmTextBox.ShowPreview(commSendCheckOk,"","",null,false,"",false,isOptOutOpen:true,optOutHow:"asked at the front desk");
					break;
			}
			frmCrmContact.SelectHistoryRow(state=="texts-thread" ? 2 : 0);
			return frmCrmContact;
		}

		private static string CrmQuietHoursForGallery() {
			return new DateTime(2026,1,1,20,0,0).ToString("t")+" to "+new DateTime(2026,1,1,8,0,0).ToString("t");
		}

		private static System.Windows.FrameworkElement CreatePatientCommText(CrmUi crmUi,string state) {
			(List<CommTimelineEntry> listEntries,List<CommText> listTexts)=TextThread();
			List<CommContact> listContacts=new List<CommContact>();
			string startingText="";
			bool isForText=false;
			if(state=="patient-comm-texts" || state=="patient-comm-entry") {
				CommContact commContact=Contacts(false)[3];
				listContacts.Add(commContact);
				foreach(CommText commText in listTexts) {
					commText.ContactNum=commContact.ContactNum;
					commText.Phone=commContact.Phone!;
				}
			}
			else {
				//No linked contact: the patient's texts by PatNum, and the one just sent (filed under the number's new contact, PatNum still null).
				listEntries=new List<CommTimelineEntry>();
				listTexts=listTexts.Take(2).ToList();
				listTexts.Add(GalleryText(48,"Outbound","Hi Casey, your crown is ready. Reply here to book the fitting.",0.5,"Sent"));
			}
			if(state=="patient-comm-entry") {
				//Where Open Dental's own text window opened (the appointment's Send Confirmation Text): the keyboard in the box, the words given.
				startingText="Casey, please confirm your appointment on Tuesday, Dec 1 at 9:00 AM. Reply C to confirm.";
				isForText=true;
			}
			FrmCrmPatientComm frmCrmPatientComm=new FrmCrmPatientComm(crmUi,601,"Casey Example",listContacts,listEntries,"+15555550104",isForText,startingText);
			RaiseLoad(frmCrmPatientComm);
			frmCrmPatientComm.ShowTexts(listTexts);
			frmCrmPatientComm.TextBand.ShowPreview(new CommSendCheck { Allowed=true,RemainingToday=180 },"",startingText,null,false,"",false);
			return frmCrmPatientComm;
		}
	}
}
