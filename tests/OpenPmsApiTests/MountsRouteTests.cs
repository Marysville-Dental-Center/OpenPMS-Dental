// MA-ROUTE-IMAGES (docs/specs/api-images-forms.md, 3.4, 3.5, 4.3 and section 11): mounts through the OpenPMS API: each gesture one request with the images as the user saw
// them, an image or a mount that somebody changed left alone and said, and a layout saved whole or not at all. Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Text.Json.Nodes;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.ImagesArea;
using B=OpenPmsDentalBusiness;

namespace OpenPmsApi.Tests {
	[TestClass]
	public class MountsRouteTests {
		private static readonly DateTime _dateTime=new DateTime(2026,3,4,9,30,0);
		private static readonly Size _size=new Size(640,480);
		private FormsKit _kit=null!;

		[TestInitialize]
		public void TestInitialize() {
			_kit=new FormsKit();
		}

		[TestCleanup]
		public void TestCleanup() {
			Assert.IsNull(MountLayoutDraft.Current,"A layout that is not edited any more reads the stored slots.");
			_kit.Dispose();
		}

		#region What is stored
		///<summary>An image as the API has it, and as the window saw it.</summary>
		private B.Document Image(long docNum,long mountItemNum=0,string teeth="") {
			B.Document document=new B.Document { DocNum=docNum,PatNum=11,FileName="File_"+docNum+".png",DateCreated=_dateTime,DocCategory=5,ImgType=B.ImageType.Radiograph,
				Description="Image "+docNum,ToothNumbers=teeth,MountItemNum=mountItemNum,Note="",Signature="",ExternalGUID="",OcrResponseData="",RawBase64="",Thumbnail="",
				ChartLetterHash="",DateTStamp=_dateTime };
			_kit.Api.Documents["/documents/"+docNum]=ToAnswer(document);
			return document;
		}

		///<summary>With the time stamp, which a save never sends.</summary>
		private static JsonObject ToAnswer(B.Document document) {
			JsonObject jsonObject=FormsKit.ToJson(document);
			jsonObject["DateTStamp"]=FormsKit.ToText(document.DateTStamp);
			return jsonObject;
		}

		private static B.Mount NewMount() {
			return new B.Mount { MountNum=40,PatNum=11,DocCategory=5,DateCreated=_dateTime,Description="Bitewings",Note="",Width=400,Height=200 };
		}

		///<summary>Mount 40: slot 61, slot 62, a text 63, and the unmounted item 64.</summary>
		private void StoreMount() {
			JsonObject whole=FormsKit.ToJson(NewMount());
			whole["Items"]=new JsonArray(
				FormsKit.ToJson(new B.MountItem { MountItemNum=64,MountNum=40,ItemOrder=-1,Width=100,Height=100,TextShowing="",ToothNumbers="" }),
				FormsKit.ToJson(new B.MountItem { MountItemNum=63,MountNum=40,ItemOrder=0,Width=100,Height=20,TextShowing="Left",FontSize=12,ToothNumbers="" }),
				FormsKit.ToJson(new B.MountItem { MountItemNum=61,MountNum=40,ItemOrder=1,Width=200,Height=200,TextShowing="",ToothNumbers="2,3" }),
				FormsKit.ToJson(new B.MountItem { MountItemNum=62,MountNum=40,ItemOrder=2,Xpos=200,Width=200,Height=200,TextShowing="",ToothNumbers="14,15" }));
			_kit.Api.Documents["/mounts/40/Whole"]=whole;
		}

		///<summary>Placed as the test says; the answer has the images that were changed.</summary>
		private void ServePlace(ApiOperation apiOperation,params (long docNum,long mountItemNum)[] arrayPlaces) {
			_kit.Api.Serve(apiOperation,call => {
				JsonArray jsonArray=new JsonArray();
				foreach((long docNum,long mountItemNum) in arrayPlaces) {
					JsonObject document=_kit.Api.Documents["/documents/"+docNum];
					document["MountItemNum"]=mountItemNum;
					document["DateTStamp"]=FormsKit.ToText(_dateTime.AddMinutes(5));
					jsonArray.Add(document.DeepClone());
				}
				return new JsonObject { ["MountNum"]=40,["Documents"]=jsonArray,["Items"]=new JsonArray() };
			});
		}

		private string ETag(long docNum) {
			return FakeSetupListsApi.ETagOf(_kit.Api.Documents["/documents/"+docNum]);
		}
		#endregion What is stored

		#region Within a mount
		[TestMethod]
		public void TwoImages_ChangePlaces_InOneRequest_WithBothAsTheUserSawThem() {
			B.Document document1=Image(81,61);
			B.Document document2=Image(82,62);
			ServePlace(ApiOperations.PlaceMountImage,(81,62),(82,61));
			string eTag1=ETag(81);
			string eTag2=ETag(82);
			MountSaves.MoveToSlot(40,document1,new B.MountItem { MountItemNum=62 },document2,null,x => _size);
			FormsKit.AssertJson("{'Gesture':'MoveToSlot','Document':{'DocNum':81,'ETag':"+JsonValue.Create(eTag1).ToJsonString()+"},'MountItemNum':62,'InSlot':{'DocNum':82,'ETag':"
				+JsonValue.Create(eTag2).ToJsonString()+"}}",_kit.GetBody());
			_kit.AssertRequests("GET /documents/81","GET /documents/82","POST /mounts/40/Place");
			Assert.AreEqual("62 61",document1.MountItemNum+" "+document2.MountItemNum);
			Assert.AreEqual(_dateTime.AddMinutes(5),document1.DateTStamp,"The next gesture starts from what is stored.");
		}

		[TestMethod]
		public void IntoAnEmptySlot_WithTheCropItHasThere() {
			B.Document document=Image(81,61);
			ServePlace(ApiOperations.PlaceMountImage,(81,62));
			MountSaves.MoveToSlot(40,document,new B.MountItem { MountItemNum=62 },null,new Rectangle(-10,20,300,200),x => _size);
			JsonObject body=_kit.GetBody();
			Assert.IsTrue(body.ContainsKey("InSlot"));
			Assert.IsNull(body["InSlot"],"It was empty, and that is said.");
			FormsKit.AssertJson("{'CropX':-10,'CropY':20,'CropW':300,'CropH':200}",body["Crop"]);
		}

		///<summary>Somebody changed the image since: nothing is sent, and the image stays as it is shown.</summary>
		[TestMethod]
		public void AnImageThatWasChanged_IsNotMoved() {
			B.Document document=Image(81,61);
			_kit.Api.Documents["/documents/81"]["DateTStamp"]=FormsKit.ToText(_dateTime.AddMinutes(1));
			ServePlace(ApiOperations.PlaceMountImage,(81,62));
			Assert.ThrowsExactly<ApiPreconditionFailedException>(() => MountSaves.MoveToSlot(40,document,new B.MountItem { MountItemNum=62 },null,null,x => _size));
			_kit.AssertRequests("GET /documents/81");
			Assert.AreEqual(61,document.MountItemNum);
		}

		///<summary>The API asks for the size of an image only when it cannot read it and findings must move.</summary>
		[TestMethod]
		public void WhenTheSizeIsAskedFor_TheGestureIsSentAgainWithIt() {
			B.Document document=Image(81,61);
			ServePlace(ApiOperations.PlaceMountImage,(81,64));
			_kit.Api.RefusalNext=new FakeSetupListsApi.Refusal(422,"image_size_required","The size of the image is needed.");
			MountSaves.Unmount(40,document,x => _size);
			JsonObject body=_kit.GetBody();
			Assert.AreEqual("Unmount 640 480",body["Gesture"]+" "+body["Document"]!["PixelWidth"]+" "+body["Document"]!["PixelHeight"]);
			_kit.AssertRequests("GET /documents/81","POST /mounts/40/Place","POST /mounts/40/Place");
			Assert.AreEqual(64,document.MountItemNum);
		}

		[TestMethod]
		public void AnUnmountedImage_GoesBackIntoItsSlot() {
			B.Document document=Image(81,64);
			B.Document documentInSlot=Image(82,61);
			ServePlace(ApiOperations.PlaceMountImage,(81,61),(82,65));
			MountSaves.Remount(40,document,new B.MountItem { MountItemNum=61 },documentInSlot,x => _size);
			JsonObject body=_kit.GetBody();
			Assert.AreEqual("Remount 81 61 82",body["Gesture"]+" "+body["Document"]!["DocNum"]+" "+body["MountItemNum"]+" "+body["InSlot"]!["DocNum"]);
			Assert.AreEqual("61 65",document.MountItemNum+" "+documentInSlot.MountItemNum);
		}
		#endregion Within a mount

		#region Out of a mount and into one
		[TestMethod]
		public void AMount_IsSplit_InOneRequest_AndWhyItWasKeptIsSaid() {
			B.Document document1=Image(81,61);
			B.Document document2=Image(82,62);
			_kit.Api.Serve(ApiOperations.SplitMount,call => new JsonObject { ["DocNums"]=new JsonArray(81,82),["MountDeleted"]=false,["KeptFor"]="Note" });
			B.MountRegroup.SplitResult splitResult=B.MountRegroup.ApplySplit(NewMount(),new List<B.Document> { document1,document2 },x => "",x => _size);
			Assert.AreEqual("",splitResult.Error);
			CollectionAssert.AreEqual(new long[] { 81,82 },splitResult.ListDocNums);
			Assert.IsFalse(splitResult.IsMountDeleted);
			Assert.AreEqual("The empty mount was kept because it has a note.",splitResult.KeptReason);
			_kit.AssertRequests("GET /documents/81","GET /documents/82","POST /mounts/40/Split");
		}

		[TestMethod]
		public void ASplit_ThatIsRefused_SaysTheProgramsOwnWords() {
			B.Document document=Image(81,61);
			_kit.Api.Serve(ApiOperations.SplitMount,call => throw new InvalidOperationException("It is refused before."));
			_kit.Api.RefusalNext=new FakeSetupListsApi.Refusal(412,"precondition_failed","It changed.");
			B.MountRegroup.SplitResult splitResult=B.MountRegroup.ApplySplit(NewMount(),new List<B.Document> { document },x => "",x => _size);
			Assert.AreEqual(B.MountRegroup.TextChangedElsewhere,splitResult.Error);
			Assert.AreEqual(0,splitResult.ListDocNums.Count);
			Assert.IsFalse(splitResult.IsMountDeleted);
		}

		[TestMethod]
		public void SingleImages_AreGrouped_InTheOrderOfTheSlots_AGridWithTheirSizes() {
			List<B.Document?> listSlots=new List<B.Document?> { Image(81),null,Image(82) };
			_kit.Api.Serve(ApiOperations.GroupImagesIntoMount,call => {
				JsonObject mount=FormsKit.ToJson(NewMount());
				FormsKit.Take(mount,call.Body);
				mount["MountNum"]=41;
				return mount;
			});
			B.MountRegroup.GroupRequest groupRequest=new B.MountRegroup.GroupRequest { PatNum=11,GridColumns=2,DocCategory=5,Description="Two views",DateCreated=_dateTime,
				ListDocumentsBySlot=listSlots,ListDocumentsOverflow=new List<B.Document> { Image(83) },FuncSizeBitmap=x => _size };
			B.MountRegroup.GroupResult groupResult=B.MountRegroup.ApplyGroup(groupRequest);
			Assert.AreEqual(" 41",groupResult.Error+" "+groupResult.MountNum);
			JsonObject body=_kit.GetBody();
			Assert.IsNull(body["Slots"]![1],"The empty slot stays empty.");
			Assert.AreEqual("81 640 480",body["Slots"]![0]!["DocNum"]+" "+body["Slots"]![0]!["PixelWidth"]+" "+body["Slots"]![0]!["PixelHeight"]);
			Assert.AreEqual("82 83 2 Two views",body["Slots"]![2]!["DocNum"]+" "+body["Unmounted"]![0]!["DocNum"]+" "+body["GridColumns"]+" "+body["Description"]);
			_kit.AssertRequests("GET /documents/81","GET /documents/82","GET /documents/83","POST /mounts/Group");
		}

		[TestMethod]
		public void ASingleImage_DroppedOnTheMount_IsInTheItemTheApiSays() {
			B.Document document=Image(81);
			ServePlace(ApiOperations.DropImageIntoMount,(81,66));
			B.MountRegroup.DropResult dropResult=B.MountRegroup.ApplyDrop(new B.MountRegroup.DropRequest { DocumentSeen=document,MountNum=40,FuncSizeBitmap=x => _size });
			Assert.AreEqual(" 66",dropResult.Error+" "+dropResult.MountItemNum);
			JsonObject body=_kit.GetBody();
			Assert.IsTrue(body["MountItemNum"]==null && body["InSlot"]==null,"the unmounted area");
			_kit.Api.RefusalNext=new FakeSetupListsApi.Refusal(409,"slot_taken","The slot has an image now.");
			document=Image(81);
			dropResult=B.MountRegroup.ApplyDrop(new B.MountRegroup.DropRequest { DocumentSeen=document,MountNum=40,MountItemNumSlot=61,FuncSizeBitmap=x => _size });
			Assert.AreNotEqual("",dropResult.Error);
			Assert.AreEqual(0,document.MountItemNum);
		}
		#endregion Out of a mount and into one

		#region The mount itself
		[TestMethod]
		public void AMount_IsMadeOnce_ByItsKey() {
			List<string> listKeys=ServeNewMounts();
			Assert.AreEqual(40,MountSaves.CreateFromDef(7,11,5).MountNum);
			FormsKit.AssertJson("{'PatNum':11,'MountDefNum':7,'DocCategory':5,'MountKey':'"+listKeys.Single()+"'}",_kit.GetBody());
			_kit.AssertRequests("POST /mounts/FromDef");
			MountSaves.CreateFromDef(7,11,5);
			Assert.AreEqual(2,listKeys.Distinct().Count(),"made since: a second one on purpose");
		}

		///<summary>Returns the keys that arrive. funcRefuse: by the number of the request, from 1.</summary>
		private List<string> ServeNewMounts(Func<int,FakeSetupListsApi.Refusal?>? funcRefuse=null) {
			List<string> listKeys=new List<string>();
			_kit.Api.Serve(ApiOperations.CreateMountFromDef,call => {
				listKeys.Add((string)call.Body["MountKey"]!);
				FakeSetupListsApi.Refusal? refusal=funcRefuse?.Invoke(listKeys.Count);
				return refusal==null ? FormsKit.ToJson(NewMount()) : throw refusal;
			});
			return listKeys;
		}

		private static FakeSetupListsApi.Refusal Refuse(int status,string code) {
			return new FakeSetupListsApi.Refusal(status,code,"Refused");
		}

		///<summary>Pressed again after no answer came: the mount that may have been made is found, not doubled; two minutes later it is another mount.</summary>
		[TestMethod]
		public void AMountWithoutAnAnswer_AskedForAgain_IsTheSame_ForTwoMinutes() {
			ManualTimeProvider manualTimeProvider=new ManualTimeProvider();
			List<string> listKeys=ServeNewMounts(x => x%2==1 ? Refuse(503,"store_unavailable") : null);
			Assert.Throws<ApiException>(() => MountSaves.CreateFromDef(7,11,5,manualTimeProvider));
			manualTimeProvider.Advance(TimeSpan.FromSeconds(100));
			Assert.AreEqual(40,MountSaves.CreateFromDef(7,11,5,manualTimeProvider).MountNum);
			Assert.AreEqual(1,listKeys.Distinct().Count());
			Assert.Throws<ApiException>(() => MountSaves.CreateFromDef(7,11,5,manualTimeProvider));
			manualTimeProvider.Advance(TimeSpan.FromSeconds(121));
			MountSaves.CreateFromDef(7,11,5,manualTimeProvider);
			Assert.AreEqual(3,listKeys.Distinct().Count());
		}

		///<summary>The mount of the first try was deleted since, or its key is another mount's: a new mount with a key of its own. The same answers to a new key are refusals.</summary>
		[TestMethod]
		[DataRow(404,"not_found")]
		[DataRow(409,"mount_key_used")]
		public void AMountKeyThatIsUsedUp_IsReplacedOnce(int status,string code) {
			List<string> listKeys=ServeNewMounts(x => x==1 ? Refuse(503,"store_unavailable") : x==2 || x==4 ? Refuse(status,code) : null);
			Assert.Throws<ApiException>(() => MountSaves.CreateFromDef(7,11,5));
			Assert.AreEqual(40,MountSaves.CreateFromDef(7,11,5).MountNum);
			Assert.AreEqual(3,listKeys.Count);
			Assert.AreEqual(listKeys[0],listKeys[1]);
			Assert.AreNotEqual(listKeys[1],listKeys[2]);
			Assert.AreEqual(code,Assert.Throws<ApiException>(() => MountSaves.CreateFromDef(7,11,5)).Code);
			Assert.AreEqual(4,listKeys.Count,"not tried again");
		}

		[TestMethod]
		public void MountInfo_SendsWhatChanged_ADragOnlyTheCategory_NothingWhenNothingDid() {
			StoreMount();
			_kit.Api.Serve(ApiOperations.UpdateMount,call => {
				FormsKit.Take(_kit.Api.Documents["/mounts/40/Whole"],call.Body);
				return _kit.Api.Documents["/mounts/40/Whole"].DeepClone();
			},call => "/mounts/40/Whole");
			B.Mount mount=NewMount();
			Assert.IsFalse(B.Mounts.SaveInfo(mount,NewMount()));
			_kit.AssertRequests();
			mount.Note="Retake in March";
			Assert.IsTrue(B.Mounts.SaveInfo(mount,NewMount()));
			FormsKit.AssertJson("{'Note':'Retake in March','Reason':'MountInfo'}",_kit.GetBody());
			_kit.AssertRequests("GET /mounts/40/Whole","PUT /mounts/40");
			B.Mount mountOld=mount.Copy();
			mount.DocCategory=6;
			MountSaves.SaveInfo(mount,mountOld,isDragged:true);
			FormsKit.AssertJson("{'DocCategory':6,'Reason':'Category'}",_kit.GetBody());
			//The same field, changed elsewhere since the window opened.
			mount.Note="Mine";
			Assert.ThrowsExactly<ApiPreconditionFailedException>(() => B.Mounts.SaveInfo(mount,NewMount()));
			Assert.AreEqual("Retake in March",(string?)_kit.Api.Documents["/mounts/40/Whole"]["Note"]);
		}

		[TestMethod]
		public void AMount_IsDeleted_WithTheImagesTheUserSaw() {
			StoreMount();
			_kit.Api.Serve(ApiOperations.DeleteMount,call => null,call => "/mounts/40/Whole");
			MountSaves.Delete(40,new[] { Image(81,61),Image(82,62) });
			List<string> listRequests=_kit.TakeRequests();
			Assert.AreEqual("GET /mounts/40/Whole | DELETE /mounts/40?WithImages=81,82",Uri.UnescapeDataString(string.Join(" | ",listRequests)));
			MountSaves.Delete(40,Array.Empty<B.Document>());
			_kit.AssertRequests("GET /mounts/40/Whole","DELETE /mounts/40");
		}

		///<summary>A mount made for a capture that got an image after all stays, and that is no error.</summary>
		[TestMethod]
		public void AnEmptyMount_IsTakenBack_OneWithAnImageStays() {
			_kit.Api.Serve(ApiOperations.DiscardMount,call => null);
			Assert.IsTrue(MountSaves.Discard(40,"SessionRefused","The sensor is not connected."));
			FormsKit.AssertJson("{'Reason':'SessionRefused','Text':'The sensor is not connected.'}",_kit.GetBody());
			Assert.IsTrue(MountSaves.Discard(40,"SessionRefused",new string('x',1001)));
			Assert.AreEqual(1000,((string)_kit.GetBody()["Text"]!).Length,"The API takes no longer one, and the empty mount would stay.");
			_kit.Api.RefusalNext=new FakeSetupListsApi.Refusal(409,"mount_has_images","An image is in it.");
			Assert.IsFalse(MountSaves.Discard(40,"SessionEmpty"));
			_kit.Api.RefusalNext=new FakeSetupListsApi.Refusal(409,"too_old","It is older than a day.");
			Assert.Throws<ApiException>(() => MountSaves.Discard(40,"SessionEmpty"));
		}
		#endregion The mount itself

		#region Layout
		private void ServeSave() {
			_kit.Api.Serve(ApiOperations.SaveMount,call => _kit.Api.Documents["/mounts/40/Whole"].DeepClone(),call => "/mounts/40/Whole");
		}

		///<summary>The layout window reads and writes the slots as always; nothing is sent until Save, and then all of it, without those of unmounted images.</summary>
		[TestMethod]
		public void ALayout_IsSavedWhole() {
			StoreMount();
			ServeSave();
			using(MountLayoutDraft mountLayoutDraft=new MountLayoutDraft(40)) {
				List<B.MountItem> listMountItems=B.MountItems.GetItemsForMount(40);
				CollectionAssert.AreEqual(new long[] { 64,63,61,62 },listMountItems.Select(x => x.MountItemNum).ToArray());
				listMountItems[2].Xpos=15;
				B.MountRegroup.UpdateMountItem(listMountItems[2]);
				B.MountItem mountItemNew=new B.MountItem { MountNum=40,Width=50,Height=50,ItemOrder=5,TextShowing="",ToothNumbers="" };
				B.MountItems.Insert(mountItemNew);
				Assert.IsTrue(mountItemNew.MountItemNum<0);
				Assert.AreEqual(5,B.MountItems.GetItemsForMount(40).Count);
				Assert.AreEqual(15,B.MountItems.GetItemsForMount(40).Single(x => x.MountItemNum==61).Xpos);
				_kit.AssertRequests("GET /mounts/40/Whole");
				mountLayoutDraft.Save(500,250);
			}
			JsonObject body=_kit.GetBody();
			_kit.AssertRequests("POST /mounts/Save");
			Assert.AreEqual("40 500 250",body["MountNum"]+" "+body["Width"]+" "+body["Height"]);
			string items=string.Join(" ",body["Items"]!.AsArray().Select(x => (x!["MountItemNum"]?.ToString()??"new")+":"+x["ItemOrder"]+":"+(x["Xpos"]?.ToString()??"0")));
			Assert.AreEqual("63:0:0 61:1:15 62:2:200 new:3:0",items);
		}

		///<summary>Add, as the window makes the slot: without a text and without teeth. It is the last slot, and no text item.</summary>
		[TestMethod]
		public void ASlotAddedToALayout_IsTheLastSlot() {
			StoreMount();
			ServeSave();
			using(MountLayoutDraft mountLayoutDraft=new MountLayoutDraft(40)) {
				B.MountItems.Insert(new B.MountItem { MountNum=40,Width=50,Height=50,ItemOrder=5 });
				B.MountItem mountItemAdded=B.MountItems.GetItemsForMount(40).Last();
				Assert.IsTrue(mountItemAdded.MountItemNum<0);
				Assert.AreEqual("",mountItemAdded.TextShowing,"The window takes what is not empty for a text item, gives it no number and puts it first.");
				Assert.AreEqual("",mountItemAdded.ToothNumbers);
				mountLayoutDraft.Save(500,250);
			}
			JsonObject body=_kit.GetBody();
			Assert.AreEqual("63:0 61:1 62:2 new:3",string.Join(" ",body["Items"]!.AsArray().Select(x => (x!["MountItemNum"]?.ToString()??"new")+":"+x["ItemOrder"])));
		}

		///<summary>Add, the slot's own window, Up and Down, as staff do it: it is the one slot all the way, and the slot's window can delete it.</summary>
		[TestMethod]
		public void ASlotAddedToALayout_IsOneSlot_AlsoAfterItsOwnWindow() {
			StoreMount();
			ServeSave();
			using(MountLayoutDraft mountLayoutDraft=new MountLayoutDraft(40)) {
				BPROCTests.WindowRig.Run(() => {
					OpenPmsDental.FrmMountLayoutEdit frmMountLayoutEdit=new OpenPmsDental.FrmMountLayoutEdit { MountCur=NewMount() };
					System.Windows.Size size=new System.Windows.Size(1000,700);//without a size it has nowhere to draw the mount
					frmMountLayoutEdit.Measure(size);
					frmMountLayoutEdit.Arrange(new System.Windows.Rect(size));
					frmMountLayoutEdit.UpdateLayout();
					BPROCTests.WindowRig.Call(frmMountLayoutEdit,"FrmMountLayoutEdit_Load");
					BPROCTests.WindowRig.Call(frmMountLayoutEdit,"butAdd_Click");
					B.MountItem mountItemAdded=B.MountItems.GetItemsForMount(40).Last();
					OpenPmsDental.FrmMountItemEdit frmMountItemEdit=new OpenPmsDental.FrmMountItemEdit { MountItemCur=mountItemAdded,IsLayout=true };
					BPROCTests.WindowRig.Call(frmMountItemEdit,"FrmMountItemEdit_Load");
					BPROCTests.WindowRig.Get<WpfControls.UI.TextVInt>(frmMountItemEdit,"textYpos").Text="5";
					BPROCTests.WindowRig.Call(frmMountItemEdit,"butSave_Click");
					Assert.IsTrue(frmMountItemEdit.IsDialogOK);
					Assert.AreEqual("64:-1:0 63:0:0 61:1:0 62:2:0 -1:3:5",DescribeLayout());
					BPROCTests.WindowRig.Call(frmMountLayoutEdit,"FillItems");
					BPROCTests.WindowRig.Set(frmMountLayoutEdit,"_selectedIndex",4);
					BPROCTests.WindowRig.Call(frmMountLayoutEdit,"butUp_Click");
					Assert.AreEqual("64:-1:0 63:0:0 61:1:0 -1:2:5 62:3:0",DescribeLayout());
					BPROCTests.WindowRig.Call(frmMountLayoutEdit,"butDown_Click");
					Assert.AreEqual("64:-1:0 63:0:0 61:1:0 62:2:0 -1:3:5",DescribeLayout());
				});
				B.MountItem mountItem=B.MountItems.GetItemsForMount(40).Last();
				Assert.IsFalse(mountItem.IsNew,"Delete in the slot's window would only close it.");
				mountLayoutDraft.Delete(mountItem);
				Assert.AreEqual("64:-1:0 63:0:0 61:1:0 62:2:0",DescribeLayout());
				mountLayoutDraft.Save(400,200);
			}
			Assert.AreEqual(3,_kit.GetBody()["Items"]!.AsArray().Count);
		}

		private static string DescribeLayout() {
			return string.Join(" ",B.MountItems.GetItemsForMount(40).Select(x => x.MountItemNum+":"+x.ItemOrder+":"+x.Ypos));
		}

		[TestMethod]
		public void ALayout_ThatIsNotSaved_LeavesTheMountAsItWas() {
			StoreMount();
			using(new MountLayoutDraft(40)) {
				B.MountItem mountItem=B.MountItems.GetItemsForMount(40).Last();
				mountItem.Width=1;
				B.MountItems.Update(mountItem);
			}
			_kit.AssertRequests("GET /mounts/40/Whole");
		}

		///<summary>Add puts a new slot above the mount, to be dragged into it. One that was left there is named and nothing is sent; dragged into the mount it is saved. A slot that
		///is stored above the mount since an earlier version stops nothing, unless it is moved further out.</summary>
		[TestMethod]
		public void ASlotAboveTheMount_IsNamed_AndTheLayoutIsNotSent() {
			StoreMount();
			_kit.Api.Documents["/mounts/40/Whole"]["Items"]![1]!["Ypos"]=-8;//the text
			ServeSave();
			using(MountLayoutDraft mountLayoutDraft=new MountLayoutDraft(40)) {
				B.MountItem mountItemNew=new B.MountItem { MountNum=40,Xpos=16,Ypos=-8,Width=200,Height=200,ItemOrder=3,TextShowing="",ToothNumbers="" };
				B.MountItems.Insert(mountItemNew);
				_kit.TakeRequests();
				ApiException ex=Assert.Throws<ApiException>(() => mountLayoutDraft.Save(400,200));
				Assert.AreEqual("Slot #3 is above or left of the mount. Please drag it into the mount, then save again.",ex.Message);
				_kit.AssertRequests();
				mountItemNew.Ypos=0;
				B.MountRegroup.UpdateMountItem(mountItemNew);
				B.MountItem mountItemText=B.MountItems.GetItemsForMount(40).Single(x => x.MountItemNum==63);
				mountItemText.Xpos=-1;
				B.MountRegroup.UpdateMountItem(mountItemText);
				StringAssert.StartsWith(Assert.Throws<ApiException>(() => mountLayoutDraft.Save(400,200)).Message,"The text \"Left\" is above");
				mountItemText.Xpos=0;
				B.MountRegroup.UpdateMountItem(mountItemText);
				mountLayoutDraft.Save(400,200);
			}
			Assert.AreEqual("-8|0|0|0",string.Join("|",_kit.GetBody()["Items"]!.AsArray().Select(x => x!["Ypos"]?.ToString()??"0")));
			_kit.AssertRequests("POST /mounts/Save");
		}

		///<summary>In both layout windows a slot is dragged to the inside of the mount; one that is larger than the mount stays at its edge, not outside of it.</summary>
		[TestMethod]
		public void ASlotThatIsDragged_StaysInTheMount() {
			Assert.AreEqual("0 50 300 0",B.MountSlotPlaces.GetInside(-20,100,400)+" "+B.MountSlotPlaces.GetInside(50,100,400)+" "+B.MountSlotPlaces.GetInside(390,100,400)+" "
				+B.MountSlotPlaces.GetInside(10,500,400));
		}

		///<summary>Outside the layout window no slot is written by itself, least of all past the API.</summary>
		[TestMethod]
		public void WithoutADraft_NoSlotIsWritten() {
			B.MountItem mountItem=new B.MountItem { MountItemNum=61,MountNum=40 };
			Assert.Throws<InvalidOperationException>(() => B.MountItems.Update(mountItem));
			Assert.Throws<InvalidOperationException>(() => B.MountItems.Insert(mountItem));
			Assert.Throws<InvalidOperationException>(() => B.Mounts.Update(NewMount()));
			Assert.Throws<InvalidOperationException>(() => B.Mounts.Delete(NewMount()));
			_kit.AssertRequests();
		}

		[TestMethod]
		public void ATextOfTheMount_IsSavedByItself_UnlessSomebodyChangedIt() {
			StoreMount();
			ServeSave();
			B.MountItem mountItemOld=new B.MountItem { MountItemNum=63,MountNum=40,ItemOrder=0,Width=100,Height=20,TextShowing="Left",FontSize=12,ToothNumbers="" };
			B.MountItem mountItem=mountItemOld.Copy();
			mountItem.TextShowing="Left side";
			MountLayoutDraft.SaveItem(mountItem,mountItemOld);
			JsonObject body=_kit.GetBody();
			Assert.AreEqual("400 200 Left side",body["Width"]+" "+body["Height"]+" "+body["Items"]![0]!["TextShowing"]);
			mountItemOld.TextShowing="Before";
			_kit.TakeRequests();
			Assert.ThrowsExactly<ApiPreconditionFailedException>(() => MountLayoutDraft.SaveItem(mountItem,mountItemOld));
			_kit.AssertRequests("GET /mounts/40/Whole");
		}
		#endregion Layout

		#region Deleted on another computer, or on a sheet
		private static FakeSetupListsApi.Refusal NotFound() {
			return new FakeSetupListsApi.Refusal(404,"not_found","Not found");
		}

		///<summary>What is gone is said: the image, the mount, or, with both still there, that the mount has changed (its slot is gone).</summary>
		[TestMethod]
		public void AGesture_SaysWhetherTheImageOrTheMountIsGone() {
			StoreMount();
			B.Document document=Image(81,61);
			_kit.Api.Serve(ApiOperations.PlaceMountImage,call => throw NotFound());
			ApiException ex=Assert.Throws<ApiException>(() => MountSaves.Unmount(40,document,x => _size));
			Assert.AreEqual("412 "+ApiPreconditionFailedException.GetUserMessage("mount"),ex.Status+" "+ex.Message);
			_kit.Api.Documents.Remove("/mounts/40/Whole");
			ex=Assert.ThrowsExactly<ApiDeletedElsewhereException>(() => MountSaves.Unmount(40,document,x => _size));
			Assert.AreEqual("This mount was deleted on another computer.",ex.Message);
			_kit.TakeRequests();
			_kit.Api.Documents.Remove("/documents/81");
			ex=Assert.ThrowsExactly<ApiDeletedElsewhereException>(() => MountSaves.Unmount(40,document,x => _size));
			Assert.AreEqual("This image was deleted on another computer.",ex.Message);
			_kit.AssertRequests("GET /documents/81");
			Assert.AreEqual(61,document.MountItemNum);
		}

		[TestMethod]
		public void AMountThatIsGone_IsSaidByItsWindows_AndDeletedWithoutAnError() {
			B.Mount mount=NewMount();
			mount.Note="Mine";
			Assert.AreEqual("This mount was deleted on another computer.",Assert.ThrowsExactly<ApiDeletedElsewhereException>(() => B.Mounts.SaveInfo(mount,NewMount())).Message);
			Assert.ThrowsExactly<ApiDeletedElsewhereException>(() => new MountLayoutDraft(40));
			B.MountItem mountItem=new B.MountItem { MountItemNum=63,MountNum=40,TextShowing="Left",ToothNumbers="" };
			Assert.ThrowsExactly<ApiDeletedElsewhereException>(() => MountLayoutDraft.SaveItem(mountItem,mountItem.Copy()));
			_kit.TakeRequests();
			MountSaves.Delete(40,new[] { Image(81,61) });
			_kit.AssertRequests("GET /mounts/40/Whole");
			_kit.Api.Serve(ApiOperations.DiscardMount,call => throw NotFound());
			Assert.IsTrue(MountSaves.Discard(40,"SessionEmpty"));
		}

		///<summary>These say already that the list was refreshed and nothing was changed, for an image that was changed and for one that is gone.</summary>
		[TestMethod]
		public void GroupSplitAndSoOn_KeepTheirSentence() {
			B.Document document=Image(81);
			_kit.Api.Documents.Remove("/documents/81");
			B.MountRegroup.GroupRequest groupRequest=new B.MountRegroup.GroupRequest { PatNum=11,DocCategory=5,DateCreated=_dateTime,
				ListDocumentsBySlot=new List<B.Document?> { document },MountDef=new B.MountDef { MountDefNum=4 } };
			Assert.AreEqual(B.MountRegroup.TextChangedElsewhere,B.MountRegroup.ApplyGroup(groupRequest).Error);
			Assert.AreEqual(B.MountRegroup.TextChangedElsewhere,B.MountRegroup.ApplySplit(NewMount(),new List<B.Document> { document },x => "",x => _size).Error);
			Assert.AreEqual(B.MountRegroup.TextChangedElsewhere,
				B.ImageTransfer.Move(new List<B.Document> { document },null,new B.Patient { PatNum=11 },new B.Patient { PatNum=12 },() => throw new AssertFailedException()).Error);
		}

		[TestMethod]
		public void ACopyOfWhatIsGone_SaysWhatItWas() {
			_kit.Api.Serve(ApiOperations.CopyImages,call => throw NotFound());
			long Copy(long docNum,long mountNum) {
				return MountSaves.Copy(docNum,mountNum,12,6,0,false,Size.Empty,out long _,out int _).Count;
			}
			Assert.AreEqual("This image was deleted on another computer.",Assert.ThrowsExactly<ApiDeletedElsewhereException>(() => Copy(81,0)).Message);
			Assert.AreEqual("This mount was deleted on another computer.",Assert.ThrowsExactly<ApiDeletedElsewhereException>(() => Copy(0,40)).Message);
			Image(81);
			Assert.IsFalse(Assert.Throws<ApiException>(() => Copy(81,0)) is ApiDeletedElsewhereException,"The image is there: it is the patient or the category.");
		}

		///<summary>The API takes a deleted document off its statements itself, so nobody is asked whether it is one's. No database is there.</summary>
		[TestMethod]
		public void AStatementsDocument_IsNotLookedFor_BeforeADelete() {
			Assert.AreEqual(0,B.Statements.GetDocNumsToDetach(new long[] { 81,82 }).Count);
		}

		[TestMethod]
		public void AMountOnASheet_IsRefusedWithTheDates_OfItsImagesFirst() {
			StoreMount();
			_kit.Api.Serve(ApiOperations.DeleteMount,call => throw new FakeSetupListsApi.Refusal(409,"on_a_sheet","A sheet shows this mount"),call => "/mounts/40/Whole");
			DateTime date=new DateTime(2026,1,5);
			B.Document[] arrayDocuments={ Image(81,61),Image(82,62) };
			string Delete(long docNumOnSheet) {
				return Assert.Throws<ApiException>(() => MountSaves.Delete(40,arrayDocuments,x => (x?.DocNum??0)==docNumOnSheet ? new List<DateTime> { date } : new List<DateTime>())).Message;
			}
			Assert.AreEqual("Cannot delete image, it is referenced by sheets with the following dates:\r\n"+date.ToShortDateString(),Delete(82));
			Assert.AreEqual("Cannot delete mount, it is referenced by sheets with the following dates:\r\n"+date.ToShortDateString(),Delete(0));
			StringAssert.StartsWith(Delete(99),"A sheet shows this mount");
		}

		///<summary>Attached to something between the program's own check and the save: the program's words, with the dates.</summary>
		[TestMethod]
		public void AMoveThatIsRefused_NamesWhatTheImageIsAttachedTo() {
			B.Document document=Image(81);
			_kit.Api.Serve(ApiOperations.MoveImagesToPatient,call => throw new FakeSetupListsApi.Refusal(409,"on_a_sheet","A sheet shows this document"));
			string Move(string refusal) {
				return B.ImageTransfer.Move(new List<B.Document> { document },null,new B.Patient { PatNum=11 },new B.Patient { PatNum=12 },() => refusal).Error;
			}
			Assert.AreEqual("The image is shown on sheets.",Move("The image is shown on sheets."));
			StringAssert.StartsWith(Move(""),"The images could not be moved: A sheet shows this document");
			_kit.Api.Serve(ApiOperations.MoveImagesToPatient,call => throw new FakeSetupListsApi.Refusal(409,"on_a_sheet","A sheet shows this document",
				x => x["references"]=new JsonArray(new JsonObject { ["kind"]="Document",["num"]=81,["text"]="document 81",["name"]="the image Bitewing, 1/5/2026" })));
			Assert.AreEqual("The images could not be moved: A sheet shows this document: the image Bitewing, 1/5/2026",Move(""));
		}
		#endregion Deleted on another computer, or on a sheet

		#region To another patient, copies
		[TestMethod]
		public void AMount_GoesToAnotherPatient_WithTheImagesInIt() {
			StoreMount();
			B.Document document=Image(81,61);
			_kit.Api.Serve(ApiOperations.MoveImagesToPatient,call => new JsonObject { ["DocNums"]=new JsonArray(81,90),["MountNum"]=40,["FilesLeft"]=0 });
			List<long> listDocNums=MountSaves.Move(new List<B.Document> { document },NewMount(),12,x => _size,out int filesLeft);
			CollectionAssert.AreEqual(new long[] { 81,90 },listDocNums,"the other image of a pair too");
			Assert.AreEqual(0,filesLeft);
			JsonObject body=_kit.GetBody();
			Assert.AreEqual("12 40 81",body["PatNum"]+" "+body["Mount"]!["MountNum"]+" "+body["Mount"]!["Documents"]![0]!["DocNum"]);
			Assert.AreEqual(FakeSetupListsApi.ETagOf(_kit.Api.Documents["/mounts/40/Whole"]),(string?)body["Mount"]!["ETag"]);
			Assert.IsFalse(body.ContainsKey("Documents"));
			_kit.AssertRequests("GET /mounts/40/Whole","GET /documents/81","POST /documents/MoveToPatient");
		}

		[TestMethod]
		public void ACopy_SaysWhichImageLostItsFindings() {
			_kit.Api.Serve(ApiOperations.CopyImages,call => new JsonObject { ["DocNums"]=new JsonArray(91,92),["MountNum"]=41,["DocNumsWithoutFindings"]=new JsonArray(92) });
			List<long> listDocNums=MountSaves.Copy(0,40,11,5,0,isWithDrawings:true,Size.Empty,out long mountNumCopy,out int countWithoutFindings);
			CollectionAssert.AreEqual(new long[] { 91,92 },listDocNums);
			Assert.AreEqual("41 1",mountNumCopy+" "+countWithoutFindings);
			FormsKit.AssertJson("{'PatNum':11,'DocCategory':5,'WithDrawings':true,'MountNum':40}",_kit.GetBody());
			MountSaves.Copy(81,0,11,5,62,isWithDrawings:false,_size,out _,out _);
			FormsKit.AssertJson("{'PatNum':11,'DocCategory':5,'WithDrawings':false,'DocNum':81,'MountItemNum':62,'PixelWidth':640,'PixelHeight':480}",_kit.GetBody());
		}
		#endregion To another patient, copies
	}
}
