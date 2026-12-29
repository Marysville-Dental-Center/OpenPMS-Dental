// READS-IMAGES (docs/specs/api-reads.md, sections 1.1 and 15.4): the Images module's change of patient, one X-ray and a mount, for their budgets (ReadBudgets.tsv). The program's own open screens ask and take
// the answers, on a thread that stands for the window's; the drawing itself is the same both ways and is not measured. Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.CompilerServices;
using CodeBase;
using DataConnectionBase;
using GroupNoteTests;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.ImagesArea;
using B=OpenPmsDentalBusiness;

namespace OpenPmsApi.Tests {
	internal static class ImagesScreens {
		private static readonly ConditionalWeakTable<ReadRig,Images> _conditionalWeakTable=new ConditionalWeakTable<ReadRig,Images>();

		public static IEnumerable<ReadScreen> GetAll() {
			Func<RecordedRequest,bool> isPicture=x => x.PathAndQuery.Split('?')[0].EndsWith("/Thumbnail",StringComparison.Ordinal) || x.PathAndQuery.Split('?')[0].EndsWith("/File",StringComparison.Ordinal);
			yield return new ReadScreen("Images, change of patient",x => Of(x).ShowPatient(0),x => Of(x).ReadPatientDirect()) { Prepare=x => Of(x).ShowPatient(1),IsPicture=isPicture };
			yield return new ReadScreen("One X-ray (up to 2.4 MB)",x => Of(x).ShowXray(),x => Of(x).ReadXrayDirect()) { Prepare=x => Of(x).ShowMount(1),IsPicture=isPicture,IsFileOnThisComputer=true };
			yield return new ReadScreen("A mount of 18 X-rays (4.5 MB)",x => Of(x).ShowMount(0),x => Of(x).ReadMountDirect()) { Prepare=x => Of(x).ShowMount(1),IsPicture=isPicture };
		}

		private static Images Of(ReadRig readRig) {
			return _conditionalWeakTable.GetValue(readRig,x => new Images(x));
		}

		///<summary>Two patients with 80 X-rays and two mounts of 18 each, served by the rig's stand-in; where times are taken they lie in a scratch database behind the rig's relay and a folder of this
		///computer.</summary>
		private sealed class Images {
			private const int XRAYS=80;
			private const int SLOTS=18;
			private readonly BlockingCollection<Action> _blockingCollection=new BlockingCollection<Action>();
			private readonly ApiScreen<ImagesModuleQuestion,ImagesModuleData> _apiScreenModule;
			private readonly ApiScreen<ImageViewQuestion,ImageViewData> _apiScreenView;
			private readonly ImagesFacts _imagesFacts;
			private readonly string _pathXray="";
			private int _countXrays;
			private int _countXraysDirect;

			public Images(ReadRig readRig) {
				if(!B.Prefs.DictIsNull()) {
					B.Prefs.ClearCache();
				}
				//As large as an X-ray of a sensor, and nothing that is compressed on its way.
				byte[] bytes=new byte[2400000];
				new Random(1).NextBytes(bytes);
				_imagesFacts=MakeFacts(bytes);
				if(readRig.Database=="") {
					B.Prefs.FillCacheFromTable(B.Crud.PrefCrud.ListToTable(Enum.GetNames(typeof(B.PrefName)).Select(x => new B.Pref { PrefName=x,ValueString="0" }).ToList()));
					B.Defs.FillCacheFromTable(B.Crud.DefCrud.ListToTable(new List<B.Def> { new B.Def { DefNum=1,Category=B.DefCat.ImageCats,ItemName="X-rays" } },"Def"));
				}
				else {
					string dbName=ScratchDb.NewName();
					readRig.ListAtEnd.Add(() => ScratchDb.Drop(dbName));
					ScratchDb.Create(dbName);
					B.Cache.Refresh(B.InvalidType.AllLocal);
					string folder=Directory.CreateTempSubdirectory("OpmsImages").FullName;
					readRig.ListAtEnd.Add(() => Directory.Delete(folder,recursive:true));
					_pathXray=Path.Combine(folder,"sample.png");
					File.WriteAllBytes(_pathXray,bytes);
					_imagesFacts.Patients.ForEach(x => {
						x.Email="";//no two patients share an address
						B.Crud.PatientCrud.Insert(x,true);
					});
					_imagesFacts.Documents.ForEach(x => B.Crud.DocumentCrud.Insert(x,true));
					_imagesFacts.Mounts.ForEach(x => B.Crud.MountCrud.Insert(x,true));
					_imagesFacts.MountItems.ForEach(x => B.Crud.MountItemCrud.Insert(x,true));
					new DataConnection().SetDb(readRig.Database,ScratchDb.GetDatabase(dbName),"root","","","",DatabaseType.MySql,true,DevDbTls.GetSslCa("127.0.0.1"));
				}
				B.Security.CurUser=new B.Userod { UserNum=7,UserName="Example" };
				PracticeClock.FuncGetPracticeTimeOverride=() => new ApiPracticeTime(TimeZoneInfo.Local,true);
				OpenPmsDentalBusiness.Api.Rows.ApiRows.FuncGetSessionOverride=() => readRig.Session;
				ImagesPractice imagesPractice=new ImagesPractice(readRig.Server,() => _imagesFacts);
				ApiEventStream apiEventStream=new ApiEventStream((x,y) => throw new InvalidOperationException(),TimeProvider.System,isPosition:true,_ => { });
				apiEventStream.History.NotePosition(new ApiEventPosition("s1",imagesPractice.Num,DateTimeOffset.Now),out _);
				ApiScreenSurroundings MakeSurroundings() => new ApiScreenSurroundings { FuncGetStream=_ => System.Threading.Tasks.Task.FromResult(apiEventStream),FuncGetSignIn=() => 1,
					FuncGetTimeZone=() => TimeZoneInfo.Local,ActionInvoke=_blockingCollection.Add };
				_apiScreenModule=new ApiScreen<ImagesModuleQuestion,ImagesModuleData>(MakeSurroundings(),"The Images module",(x,y) => new ImagesModuleData(x,y),_ => { },(x,ex) => { });
				_apiScreenView=new ApiScreen<ImageViewQuestion,ImageViewData>(MakeSurroundings(),"An image",(x,y) => new ImageViewData(x,y),_ => { },(x,ex) => { });
				readRig.ListAtEnd.Add(() => {
					_apiScreenModule.Dispose();
					_apiScreenView.Dispose();
					apiEventStream.Dispose();
					PracticeClock.FuncGetPracticeTimeOverride=null;
					OpenPmsDentalBusiness.Api.Rows.ApiRows.FuncGetSessionOverride=null;
					B.Security.CurUser=null;
					B.Prefs.ClearCache();
					B.Defs.ClearCache();
				});
			}

			private static ImagesFacts MakeFacts(byte[] bytes) {
				ImagesFacts imagesFacts=ImagesPractice.MakeFacts(XRAYS);
				imagesFacts.FuncGetFile=_ => bytes;
				foreach(long mountNum in new long[] { 1,2 }) {
					imagesFacts.Mounts.Add(new B.Mount { MountNum=mountNum,PatNum=10,Description="Full mouth",DateCreated=new DateTime(2026,5,6),Width=1800,Height=900 });
					for(int i=1;i<=SLOTS;i++) {
						long mountItemNum=mountNum*100+i;
						imagesFacts.MountItems.Add(new B.MountItem { MountItemNum=mountItemNum,MountNum=mountNum,ItemOrder=i,Xpos=i*10,Width=100,Height=80 });
						imagesFacts.Documents.Add(new B.Document { DocNum=5000+mountItemNum,PatNum=10,MountItemNum=mountItemNum,FileName="Slot"+mountItemNum+".png",DateCreated=new DateTime(2026,5,6),
							ImgType=B.ImageType.Radiograph });
					}
				}
				return imagesFacts;
			}

			private void WaitFor(Func<ScreenLoadState> funcGetState) {
				System.Diagnostics.Stopwatch stopwatch=System.Diagnostics.Stopwatch.StartNew();
				while(funcGetState()!=ScreenLoadState.Shown) {
					Assert.IsTrue(stopwatch.ElapsedMilliseconds<30000,"It was not shown.");
					if(_blockingCollection.TryTake(out Action? action,50)) {
						action();
					}
				}
			}

			public void ShowPatient(int index) {
				_apiScreenModule.Ask(new ImagesModuleQuestion(index==0 ? 10 : 20));
				WaitFor(() => _apiScreenModule.State);
			}

			///<summary>Another one each time, as nobody waits for one that was seen. Until its file is here.</summary>
			public void ShowXray() {
				ImageViewQuestion imageViewQuestion=new ImageViewQuestion(1001+_countXrays++%XRAYS,0,10);
				_apiScreenView.Ask(imageViewQuestion);
				WaitFor(() => _apiScreenView.State);
				Assert.IsTrue(ImageFiles.GetBytes(_apiScreenView.Shown!.Document!).Length>0);
			}

			public void ShowMount(int index) {
				_apiScreenView.Ask(new ImageViewQuestion(0,index+1,10));
				WaitFor(() => _apiScreenView.State);
			}

			public void ReadPatientDirect() {
				B.Patients.GetFamily(10);
				B.Documents.GetTreeListTableForPatient(10,B.Prefs.GetBoolNoCache(B.PrefName.ImagingOrderDescending));
			}

			public void ReadXrayDirect() {
				B.Document document=B.Documents.GetByNum(1001+_countXraysDirect++%XRAYS);
				B.DocumentAdjusts.GetForDoc(document.DocNum);
				B.ImageDraws.RefreshForDoc(document.DocNum);
				File.ReadAllBytes(_pathXray);
			}

			public void ReadMountDirect() {
				B.Mounts.GetByNum(1);
				B.ImageDraws.RefreshForMount(1);
				List<B.MountItem> listMountItems=B.MountItems.GetItemsForMount(1);
				B.Document[] arrayDocuments=B.Documents.GetDocumentsForMountItems(listMountItems);
				B.DocumentAdjusts.GetForDocs(arrayDocuments.Where(x => x!=null).Select(x => x.DocNum).ToList());
			}
		}
	}
}
