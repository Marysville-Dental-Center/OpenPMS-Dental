// The Images area: X-rays as a capture session files them, photos and videos as a camera session does, unassigned captures, and the answers of the image analysis
// (docs/specs/api-images-forms.md, sections 4 and 7; port note MA-ROUTE-IMAGES). No sensor, camera or analysis service is asked.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Reflection;
using CodeBase;
using ImagingCapture.Photo;
using ImagingCapture.Recovery;
using ImagingCapture.Save;
using ImagingCapture.Session;
using ImagingDeviceManager.Capture;
using OpenPmsDental.UI;
using OpenPmsDentalBusiness;
using static ApiTrialTests.Actions.ImagesCaptureParts;
using static ApiTrialTests.Actions.ImagesModule;
using static ApiTrialTests.WindowParts;
using Answers=OpenPmsDentalBusiness.Pearl;
using PearlBridge=OpenPmsDentalBusiness.Bridges.Pearl;

namespace ApiTrialTests.Actions {
	public static class ImagesCaptureActions {
		private const long CATEGORY_ORIGINALS=137;
		private const EnumPermType CREATE=EnumPermType.ImageCreate;
		private const EnumPermType EDIT=EnumPermType.ImageEdit;
		private const EnumPermType DELETE=EnumPermType.ImageDelete;
		private const string WHAT_HAPPENED="the sensor software closed after an enable without delivering an image.";

		public static readonly TrialAction[] Actions=new[] {
			#region X-rays
			new TrialAction("An X-ray is taken into a slot",ArrangeMount,x => Take(x,MakeRequest(x,1,MakeImage8(),GetSlot(x,"slot2")))) { Permission=CREATE },
			new TrialAction("An X-ray is taken without a mount",ArrangePatients,x => Take(x,MakeRequest(x,2,MakeImage8(),new RadiographTarget { ToothNumbers="8,9" }))) { Permission=CREATE },
			new TrialAction("An X-ray is taken for a mount whose slots are full",ArrangeFullMount,x =>
				Take(x,MakeRequest(x,3,MakeImage8(),new RadiographTarget { Mount=Mounts.GetByNum(x.Keys["mount"]) }))) { Permission=CREATE },
			new TrialAction("An X-ray is taken into a slot that turns and flips what it gets",x => {
				ArrangeMount(x);
				MountItem mountItem=MountItems.GetOne(x.Keys["slot2"]);
				mountItem.RotateOnAcquire=90;
				MountItems.Update(mountItem);
				Mount mount=Mounts.GetByNum(x.Keys["mount"]);
				Mount mountOld=mount.Copy();
				mount.FlipOnAcquire=true;
				Mounts.Update(mount,mountOld);
			},x => Take(x,MakeRequest(x,4,MakeImage8(),GetSlot(x,"slot2")))) { Permission=CREATE },
			new TrialAction("An X-ray is taken into a slot that somebody else filled meanwhile",ArrangeMountAndPicture,x => Take(x,MakeRequest(x,5,MakeImage8(),(RadiographTarget)x.Kept["target"])))
				{ Permission=CREATE,Read=x => x.Kept["target"]=GetSlot(x,"slot2"),Between=x => ChangeLater(GetDocument(x,"single"),y => y.MountItemNum=x.Keys["slot2"]) },
			new TrialAction("A 16-bit X-ray is taken into a slot",ArrangeMount,x => Take(x,MakeRequest(x,6,MakeImage16(),GetSlot(x,"slot2")))) { Permission=CREATE },
			new TrialAction("A 16-bit X-ray is taken into a slot, its original goes to the category for originals",ArrangeMount,x => {
				RadiographSaveRequest radiographSaveRequest=MakeRequest(x,7,MakeImage16WithDisplay(),GetSlot(x,"slot2"));
				radiographSaveRequest.RawCategory=CATEGORY_ORIGINALS;
				Take(x,radiographSaveRequest);
			}) { Permission=CREATE },
			new TrialAction("The module finds a 16-bit X-ray that another program put into the folder",x => {
				ArrangePicture(x);
				PutIntoFolder(x,MakeDicomFile(x,8));
			},x => InModule(x,EnumImageNodeType.Document,x.Keys["document"],controlImages => { })) { Permission=EnumPermType.ImagingModule },
			new TrialAction("A 16-bit X-ray is imported from a file",ArrangePatients,x =>
				x.SayKey("New","document",ImageStore.Import(MakeDicomFile(x,9),ImagesActions.CATEGORY,GetPatient(x)).DocNum)) { Permission=CREATE },
			new TrialAction("An X-ray of a mount is taken again",ArrangeMount,x => {
				CaptureSessionController captureSessionController=MakeController(x,10,mountItemNumRetake:x.Keys["slot1"]);
				Press(captureSessionController,"Retake");
				x.Say("Notice",captureSessionController.NoticeText);
				x.Say("Not done because",captureSessionController.RedStripText);
			}) { Permission=EDIT,DaysAgo=1 },
			new TrialAction("A slot is to turn every X-ray as this one was turned",ArrangeTurned,x => {
				MountDefs.RefreshCache();
				CaptureSessionController captureSessionController=MakeController(x,11,mountDef:MountDefs.GetDeepCopy().Single(y => y.MountDefNum==x.Keys["mountdef"]));
				SetProperty(captureSessionController,nameof(captureSessionController.LastSavedDocument),GetDocument(x));
				SetProperty(captureSessionController,nameof(captureSessionController.LastSavedMountItem),MountItems.GetOne(x.Keys["slot1"]));
				x.Say("Done",captureSessionController.AlwaysRotateSlot());
				x.Say("Notice",captureSessionController.NoticeText);
			}) { Permission=EnumPermType.Setup,User=TrialUser.Administrator },
			new TrialAction("The sensor's software closes without an image",ArrangeMount,x => new OdCaptureSessionStore().MakeLogEntry(CREATE,x.Keys["patient"],
				CaptureAuditText.GetCaptureEventText(WHAT_HAPPENED,DEVICE,0,"Slot 2 (teeth 19)",GetSession(12)),0)) { Permission=CREATE },
			new TrialAction("A capture session ends",ArrangeMount,x => new OdCaptureSessionStore().MakeLogEntry(CREATE,x.Keys["patient"],CaptureAuditText.GetSessionSummaryText(MakeSummary(x,13)),0))
				{ Permission=CREATE },
			new TrialAction("An image comes after its capture session ended",ArrangeMount,x =>
				new OdCaptureSessionStore().MakeLogEntry(CREATE,x.Keys["patient"],CaptureAuditText.GetSessionSummaryUpdateText(MakeSummary(x,14)),0)) { Permission=CREATE },
			#endregion X-rays

			#region Photos and videos
			new TrialAction("A photo is taken into a slot",ArrangeMount,x => TakePhoto(x,21,GetPlan(x))) { Permission=CREATE },
			new TrialAction("A photo is taken in a mirror and turned, for teeth of its own",ArrangeMount,x => {
				PhotoShotPlan photoShotPlan=GetPlan(x);
				photoShotPlan.IsFlipped=true;
				photoShotPlan.DegreesRotated=180;
				photoShotPlan.ToothNumbers="18-20";
				TakePhoto(x,22,photoShotPlan);
			}) { Permission=CREATE },
			new TrialAction("A quick photo is taken",ArrangePatients,x => TakePhoto(x,23,new PhotoShotPlan())) { Permission=CREATE },
			new TrialAction("A photo is taken into a slot that somebody else filled meanwhile",ArrangeMountAndPicture,x => TakePhoto(x,24,(PhotoShotPlan)x.Kept["plan"]))
				{ Permission=CREATE,Read=x => x.Kept["plan"]=GetPlan(x),Between=x => ChangeLater(GetDocument(x,"single"),y => y.MountItemNum=x.Keys["slot2"]) },
			new TrialAction("A photo of a mount is taken again",ArrangeMount,x =>
				new OdPhotoStore().MoveToRetake(GetDocument(x),x.Keys["mount"],new PhotoSlot { ItemOrder=1 }.GetLabel(),x.Keys["patient"])) { Permission=EDIT,DaysAgo=1 },
			new TrialAction("A video is recorded",ArrangePatients,x => {
				string path=Path.Combine(x.Folder,"recording.mp4");
				File.WriteAllBytes(path,Enumerable.Range(0,4000).Select(y => (byte)(y*11%256)).ToArray());
				Document? document=VideoFiles.Import(new OdPhotoStore(),path,x.Keys["patient"],ImagesActions.CATEGORY,"3",Taken,TimeSpan.FromSeconds(42),out string error,out bool isWaiting,GetSession(25));
				x.Say("Not saved because",error);
				x.Say("Waits",isWaiting);
				x.SayKey("Video","document",document?.DocNum??0);
			}) { Permission=CREATE },
			#endregion Photos and videos

			#region Unassigned captures
			new TrialAction("An unassigned capture goes into its slot",ArrangeMount,x => SayFiled(x,MakeFiler(x).Assign(KeepUnassigned(x,31),ImagesActions.CATEGORY,0))) { Permission=CREATE },
			new TrialAction("An unassigned capture whose slot has an image by now",x => {
				ArrangeMountAndPicture(x);
				Change(GetDocument(x,"single"),y => y.MountItemNum=x.Keys["slot2"]);
			},x => SayFiled(x,MakeFiler(x).Assign(KeepUnassigned(x,32),ImagesActions.CATEGORY,0))) { Permission=CREATE },
			new TrialAction("An unassigned capture is filed for another patient",ArrangeMount,x =>
				SayFiled(x,MakeFiler(x).Reassign(KeepUnassigned(x,33),Patients.GetPat(x.Keys["other"]),"The wrong chart was open",ImagesActions.CATEGORY))) { Permission=EDIT,DaysAgo=1 },
			new TrialAction("An unassigned capture is discarded",ArrangeMount,x => SayFiled(x,MakeFiler(x).Discard(KeepUnassigned(x,34))))
				{ Permission=DELETE,DaysAgo=1,User=TrialUser.Administrator },
			#endregion Unassigned captures

			#region The analysis
			new TrialAction("The analysis answers with findings",x => ArrangeSent(x,EnumPearlStatus.TimedOut),x => GetAnswer(x,new Answers.Result { is_completed=true,annotations=GetFindings(),
				toothParts=new[] { GetToothPart(new Answers.Polygon { x=0.1,y=0.1 },new Answers.Polygon { x=0.3,y=0.1 },new Answers.Polygon { x=0.3,y=0.4 }) } })) { Permission=CREATE },
			new TrialAction("The analysis answers for an X-ray in a mount",x => {
				ArrangeMount(x);
				AddRequest(x,EnumPearlStatus.TimedOut);
			},x => GetAnswer(x,new Answers.Result { is_completed=true,annotations=GetFindings(),toothParts=Array.Empty<Answers.ToothPart>() })) { Permission=CREATE },
			new TrialAction("The analysis answers with findings, one of which has no points",x => ArrangeSent(x,EnumPearlStatus.TimedOut),x => GetAnswer(x,new Answers.Result { is_completed=true,
				annotations=GetFindings(),toothParts=new[] { GetToothPart(),new Answers.ToothPart { polygon=null } } })) { Permission=CREATE },
			new TrialAction("The analysis finds nothing",x => ArrangeSent(x,EnumPearlStatus.TimedOut),x => GetAnswer(x,new Answers.Result { is_completed=true,
				annotations=Array.Empty<Answers.Annotation>(),toothParts=Array.Empty<Answers.ToothPart>() })) { Permission=CREATE },
			new TrialAction("The analysis refuses the image",x => ArrangeSent(x,EnumPearlStatus.TimedOut),x => GetAnswer(x,new Answers.Result { is_rejected=true })) { Permission=CREATE },
			new TrialAction("The analysis cannot be asked for its answer",x => ArrangeSent(x,EnumPearlStatus.TimedOut),x => GetAnswer(x,null)) { Permission=CREATE },
			new TrialAction("An image is sent to the analysis",ArrangePicture,x => Send(x,"trial-request-sent")) { Permission=CREATE },
			new TrialAction("An image is sent again after its upload failed",x => ArrangeSent(x,EnumPearlStatus.ErrorUploading),x => Send(x,"trial-request-again")) { Permission=CREATE },
			new TrialAction("The upload to the analysis fails",x => ArrangeSent(x,EnumPearlStatus.Uploading),x => PearlRequests.SetUploadFailed(x.Keys["document"])) { Permission=CREATE },
			new TrialAction("The program was closed while an image waited for the analysis",x => ArrangeSent(x,EnumPearlStatus.Polling),x => {
				using Bitmap bitmap=ImagesFiles.Draw();
				using PearlBridge? pearl=PearlBridge.SetupPearlForSendingSingle(GetPatient(x),GetDocument(x),bitmap);
				x.Say("It can be sent again",pearl!=null);
			}) { Permission=CREATE,ChangesNothing="the module only asks whether it may be sent again" },
			new TrialAction("The findings of the analysis are deleted, what staff drew stays",x => {
				ArrangeSent(x,EnumPearlStatus.Received);
				AddFinding(x.Keys["document"]);
				AddLine(x.Keys["document"]);
			},x => InModule(x,EnumImageNodeType.Document,x.Keys["document"],controlImages => Press(controlImages,"pearl_EventClickDeleteAnnotations"))) { Permission=EDIT,DaysAgo=1 },
			#endregion The analysis
		};

		public static readonly TrialRace[] Races=new[] {
			new TrialRace("Two X-rays are taken for one slot",ArrangeEmptyMount,x => Take(x,MakeRequest(x,41,MakeImage8(),GetSlot(x,"slot1"))),x => Take(x,MakeRequest(x,42,MakeImage8(),GetSlot(x,"slot1"))),
				x => x.Say("X-rays of the patient",Documents.GetAllWithPat(x.Keys["patient"]).Count())) { Permission=EnumPermType.ImagingModule },
		};

		#region X-rays
		private static string MakeDicomFile(TrialContext trialContext,int session) {
			RadiographSavePlan radiographSavePlan=RadiographSavePlanner.Plan(MakeRequest(trialContext,session,MakeImage16(),new RadiographTarget { Mount=new Mount { Description="Of another program" },MountItem=new MountItem { ItemOrder=1,Width=160,Height=160,ToothNumbers="8",TextShowing="" } }),Taken);
			if(!radiographSavePlan.IsSavable) {
				throw new InvalidOperationException("The made-up X-ray is not one: "+radiographSavePlan.Error);
			}
			string path=Path.Combine(trialContext.Folder,"xray"+radiographSavePlan.FileExtension);
			File.WriteAllBytes(path,radiographSavePlan.FileBytes);
			File.SetLastWriteTime(path,Taken);
			return path;
		}

		///<summary>A mount that was just made from its layout, with an X-ray that was turned by hand.</summary>
		private static void ArrangeTurned(TrialContext trialContext) {
			ArrangeMount(trialContext);
			Change(GetDocument(trialContext),x => x.DegreesRotated=90);
			trialContext.Keys["mountdef"]=MountDefs.Insert(new MountDef { Description="Two views that turn",ItemOrder=MountDefs.GetDeepCopy().Count,Width=320,Height=200,ColorBack=Color.Black,
				ColorFore=Color.White,ColorTextBack=Color.Black,DefaultCat=ImagesActions.CATEGORY,ScaleValue="" });
			MountItemDefs.Insert(new MountItemDef { MountDefNum=trialContext.Keys["mountdef"],ItemOrder=1,Xpos=10,Ypos=20,Width=160,Height=160,ToothNumbers="8",TextShowing="" });
			MountItemDefs.Insert(new MountItemDef { MountDefNum=trialContext.Keys["mountdef"],ItemOrder=2,Xpos=200,Ypos=30,Width=100,Height=130,ToothNumbers="19",TextShowing="" });
			MountDefs.RefreshCache();
		}

		///<summary>What the session keeps of the X-ray it shows, which only its own save sets.</summary>
		private static void SetProperty(CaptureSessionController captureSessionController,string name,object value) {
			PropertyInfo propertyInfo=typeof(CaptureSessionController).GetProperty(name)??throw new MissingMemberException(nameof(CaptureSessionController),name);
			propertyInfo.SetValue(captureSessionController,value);
		}

		private static CaptureSessionSummary MakeSummary(TrialContext trialContext,int session) {
			return new CaptureSessionSummary { PatNum=trialContext.Keys["patient"],DeviceDescription=DEVICE,SessionGuid=GetSession(session),MountNum=trialContext.Keys["mount"],CountImages=1,CountRetakes=1,
				ListDocNums=new List<long> { trialContext.Keys["document"] },DateTimeStarted=Taken,DateTimeEnded=Taken.AddMinutes(4) };
		}
		#endregion X-rays

		#region Photos
		private static PhotoShotPlan GetPlan(TrialContext trialContext) {
			return new PhotoShotPlan { MountItemNum=trialContext.Keys["slot2"],MountNum=trialContext.Keys["mount"],ToothNumbers="19" };
		}

		private static void TakePhoto(TrialContext trialContext,int session,PhotoShotPlan photoShotPlan) {
			photoShotPlan.CaptureKey=GetSession(session);
			photoShotPlan.DateTimeTaken=Taken;
			using Bitmap bitmap=ImagesFiles.Draw(shade:60);
			PhotoSaveResult photoSaveResult=PhotoSaver.Save(new OdPhotoStore(),bitmap,photoShotPlan,trialContext.Keys["patient"],ImagesActions.CATEGORY);
			trialContext.Say("In its place",photoSaveResult.IsPlaced);
			trialContext.Say("Not as planned because",photoSaveResult.Error);
			trialContext.SayKey("Photo","document",photoSaveResult.Document?.DocNum??0);
		}
		#endregion Photos

		#region The analysis
		private static void ArrangeSent(TrialContext trialContext,EnumPearlStatus enumPearlStatus) {
			ArrangePicture(trialContext);
			AddRequest(trialContext,enumPearlStatus);
		}

		///<summary>The image was sent yesterday.</summary>
		private static void AddRequest(TrialContext trialContext,EnumPearlStatus enumPearlStatus) {
			DataCore.NonQ("DELETE FROM pearlrequest WHERE RequestId='trial-request'");//an action before may have sent another image under this number
			PearlRequests.Insert(new PearlRequest { DocNum=trialContext.Keys["document"],RequestId="trial-request",RequestStatus=enumPearlStatus,DateTSent=Taken,DateTChecked=Taken.AddMinutes(1) });
		}

		///<summary>A measurement, and an outline.</summary>
		private static Answers.Annotation[] GetFindings() {
			return new[] {
				new Answers.Annotation { category_id=Answers.EnumCategory.Measurements,stroke_color="#FFFFFFFF",line_segment=new Answers.LineSegment { x1=20,y1=20,x2=60,y2=40 },
					text=new Answers.Text { text="3.2mm",x=30,y=50 } },
				new Answers.Annotation { category_id=Answers.EnumCategory.Filling,stroke_color="#FF00FF00",polygon=new[] { new Answers.Polygon { x=0.5,y=0.5 },new Answers.Polygon { x=0.6,y=0.5 },
					new Answers.Polygon { x=0.6,y=0.7 } } },
			};
		}

		private static Answers.ToothPart GetToothPart(params Answers.Polygon[] arrayPoints) {
			return new Answers.ToothPart { condition_id=Answers.EnumCondition.Enamel,polygon=arrayPoints };
		}

		///<summary>The image is asked for again: the service has it, and this is its answer. null: it cannot be reached. The bridge's own worker, on this thread.</summary>
		private static void GetAnswer(TrialContext trialContext,Answers.Result? result) {
			Document document=GetDocument(trialContext);
			MountItem? mountItem=document.MountItemNum==0 ? null : MountItems.GetOne(document.MountItemNum);
			bool isUnitTestWas=ODBuild.IsUnitTest;
			Answers.IPearlApiClient pearlApiClientWas=Answers.PearlApiClient.Inst;
			try {
				ODBuild.IsUnitTest=true;//else a Debug build makes up an answer of its own
				Answers.PearlApiClient.Inst=new Answers.PearlApiClientMock { FuncGetImageByRequestIdOutput=(organizationId,requestId) =>
					new Answers.ImageRequestIdResponse { result=result??throw new IOException("The service cannot be reached.") } };
				using Bitmap bitmap=ImagesFiles.Draw();
				using PearlBridge? pearl=PearlBridge.SetupPearlForSendingSingle(GetPatient(trialContext),document,bitmap,mountItem:mountItem);
				trialContext.Say("Asked",pearl!=null);
				pearl?.SendOnThreadWorker(new ODThread(x => { }));
			}
			catch(Exception ex) when(result==null) {
				trialContext.Say("An alert says",ex.Message);
			}
			finally {
				Answers.PearlApiClient.Inst=pearlApiClientWas;
				ODBuild.IsUnitTest=isUnitTestWas;
			}
		}

		///<summary>What the client of the service stores while it sends an image. The number of a request is a random one in the program.</summary>
		private static void Send(TrialContext trialContext,string requestId) {
			long docNum=trialContext.Keys["document"];
			trialContext.Say("Asked again as",PearlRequests.PrepareToSend(PearlRequests.GetOneByDocNum(docNum)));
			PearlRequest pearlRequest=new PearlRequest { DocNum=docNum,RequestId=requestId,RequestStatus=EnumPearlStatus.Uploading };
			PearlRequests.Insert(pearlRequest);
			pearlRequest.RequestStatus=EnumPearlStatus.Polling;
			pearlRequest.DateTSent=DateTime.Now;
			PearlRequests.Update(pearlRequest);
		}
		#endregion The analysis
	}
}
