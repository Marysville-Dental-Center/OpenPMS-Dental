using System;
using System.Collections.Generic;
using System.Data;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using OpenPmsDentalBusiness;

namespace OpenPmsDentalBusiness {
	public class Mounts {
		///<summary></summary>
		public static List<Mount> GetPatientData(long patNum) {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				return Meth.GetObject<List<Mount>>(MethodBase.GetCurrentMethod(),patNum);
			}
			string command="SELECT * FROM mount WHERE PatNum="+POut.Long(patNum)
				+" ORDER BY DateCreated";
			return Crud.MountCrud.SelectMany(command);
		}

		public static long Insert(Mount mount){
			Api.ImagesArea.ImagesCalls.CheckDirect("Mounts.Insert");
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				mount.MountNum=Meth.GetLong(MethodBase.GetCurrentMethod(),mount);
				return mount.MountNum;
			}
			return Crud.MountCrud.Insert(mount);
		}

		public static void Update(Mount mount){
			Api.ImagesArea.ImagesCalls.CheckDirect("Mounts.Update");
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				Meth.GetVoid(MethodBase.GetCurrentMethod(),mount);
				return;
			}
			Crud.MountCrud.Update(mount);
		}

		///<summary>Writes only the changed columns. True when there were any.</summary>
		public static bool Update(Mount mount,Mount mountOld){
			Api.ImagesArea.ImagesCalls.CheckDirect("Mounts.Update");
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				return Meth.GetBool(MethodBase.GetCurrentMethod(),mount,mountOld);
			}
			return Crud.MountCrud.Update(mount,mountOld);
		}

		///<summary>True when Update(mount,mountOld) would write something.</summary>
		public static bool IsInfoChanged(Mount mount,Mount mountOld){
			Meth.NoCheckMiddleTierRole();
			return Crud.MountCrud.UpdateComparison(mount,mountOld);
		}

		///<summary>BUGS-IMAGES 12: saves what Mount Info changed (mount) against mountOld: the changed columns, the images' category with the mount's, and the log lines. The caller has checked ImageSignaturePermissions.IsAuthorizedToEditMount. False, with nothing written, when nothing changed.</summary>
		public static bool SaveInfo(Mount mount,Mount mountOld){
			Meth.NoCheckMiddleTierRole();
			if(Api.ImagesArea.ImagesCalls.IsOn()) {//MA-ROUTE-IMAGES: all of it by the API; throws ApiException
				return Api.ImagesArea.MountSaves.SaveInfo(mount,mountOld);
			}
			if(!Update(mount,mountOld)) {
				return false;
			}
			SecurityLogs.MakeLogEntry(EnumPermType.ImageEdit,mount.PatNum,"Mount Edited: "+mount.Description+" with category "+Defs.GetName(DefCat.ImageCats,mount.DocCategory));
			if(mount.DocCategory==mountOld.DocCategory) {
				return true;
			}
			Documents.UpdateDocCategoryForMountItems(mount.MountNum,mount.DocCategory);
			Document[] documentArray=Documents.GetDocumentsForMountItems(MountItems.GetItemsForMount(mount.MountNum));
			for(int i=0;i<documentArray.Length;i++) {
				ImageSignaturePermissions.LogSignedImageEdited(documentArray[i],"moved to category "+Defs.GetName(DefCat.ImageCats,mount.DocCategory));//signed ones only
			}
			return true;
		}


		///<summary>Should already have checked that no images are attached.</summary>
		public static void Delete(Mount mount){
			Api.ImagesArea.ImagesCalls.CheckDirect("Mounts.Delete");
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				Meth.GetVoid(MethodBase.GetCurrentMethod(),mount);
				return;
			}
			string command="DELETE FROM mount WHERE MountNum='"+POut.Long(mount.MountNum)+"'";
			Db.NonQ(command);
			MountItemGuides.DeleteForMount(mount.MountNum);//the slots' camera guides, before the slots they are found through
			command="DELETE FROM mountitem WHERE MountNum='"+POut.Long(mount.MountNum)+"'";
			Db.NonQ(command);
		}

		///<summary>Returns a single mount object corresponding to the given mount number key.</summary>
		public static Mount GetByNum(long mountNum) {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				return Meth.GetObject<Mount>(MethodBase.GetCurrentMethod(),mountNum);
			}
			Mount mount=Api.ImagesArea.ImageFiles.IsOn ? Api.ImagesArea.ImageRecords.GetMount(mountNum,0) : Crud.MountCrud.SelectOne(mountNum);//READS-IMAGES: getMountView
			if(mount==null){
				return new Mount();
			}
			return mount;
		}

		///<summary>MountItems are included.  Everything has been inserted into the database.</summary>
		public static Mount CreateMountFromDef(MountDef mountDef, long patNum, long docCategory){
			Meth.NoCheckMiddleTierRole();
			if(Api.ImagesArea.ImagesCalls.IsOn()) {//MA-ROUTE-IMAGES: throws ApiException
				return Api.ImagesArea.MountSaves.CreateFromDef(mountDef.MountDefNum,patNum,docCategory);
			}
			Mount mount=new Mount();
			mount.PatNum=patNum;
			mount.DocCategory=docCategory;//this was already decided one level up
			mount.DateCreated=DateTime.Now;
			mount.Description=mountDef.Description;
			mount.Note="";
			mount.Width=mountDef.Width;
			mount.Height=mountDef.Height;
			mount.ColorBack=mountDef.ColorBack;
			mount.ColorFore=mountDef.ColorFore;
			mount.ColorTextBack=mountDef.ColorTextBack;
			//mount.ScaleValue=mountDef.ScaleValue;//see below
			mount.FlipOnAcquire=mountDef.FlipOnAcquire;
			mount.AdjModeAfterSeries=mountDef.AdjModeAfterSeries;
			mount.MountNum=Insert(mount);
			//mount.ListMountItems=new List<MountItem>();
			List<MountItemDef> listMountItemDefs=MountItemDefs.GetForMountDef(mountDef.MountDefNum);
			List<MountItemDefGuide> listMountItemDefGuides=MountItemDefGuides.GetForMountItemDefs(listMountItemDefs.Select(x => x.MountItemDefNum).ToList());
			for(int i=0;i<listMountItemDefs.Count;i++){
				MountItem mountItem=new MountItem();
				mountItem.MountNum=mount.MountNum;
				mountItem.Xpos=listMountItemDefs[i].Xpos;
				mountItem.Ypos=listMountItemDefs[i].Ypos;
				mountItem.ItemOrder=listMountItemDefs[i].ItemOrder;
				mountItem.Width=listMountItemDefs[i].Width;
				mountItem.Height=listMountItemDefs[i].Height;
				mountItem.RotateOnAcquire=listMountItemDefs[i].RotateOnAcquire;
				mountItem.ToothNumbers=listMountItemDefs[i].ToothNumbers;
				mountItem.TextShowing=listMountItemDefs[i].TextShowing;
				mountItem.FontSize=listMountItemDefs[i].FontSize;
				mountItem.MountItemNum=MountItems.Insert(mountItem);
				MountItemDefGuide mountItemDefGuide=listMountItemDefGuides.Find(x => x.MountItemDefNum==listMountItemDefs[i].MountItemDefNum);
				if(mountItemDefGuide!=null) {//the camera guide of the slot, copied because a mount does not keep its MountDefNum
					MountItemGuides.Upsert(new MountItemGuide { MountItemNum=mountItem.MountItemNum,GuideLabel=mountItemDefGuide.GuideLabel,
						IsMirror=mountItemDefGuide.IsMirror,SlotKind=mountItemDefGuide.SlotKind });
				}
				//mount.ListMountItems.Add(mountItem);
			}
			if(mountDef.ScaleValue!=""){
				ImageDraw imageDraw=new ImageDraw();
				imageDraw.MountNum=mount.MountNum;
				imageDraw.DrawType=ImageDrawType.ScaleValue;
				imageDraw.DrawingSegment=mountDef.ScaleValue;
				ImageDraws.Insert(imageDraw);
			}
			return mount;
		}

		///<summary>Gets the thumbnail image for the given mount. Like documents, the thumbnail for every mount is in a subfolder named 'Thumbnails' within each patient's images folder.  For now, they will be 100x100, although we might change that. Thumbnail file names are "Mount"+MountNum+".jpg". Example: ..\SmithJohn425\Thumbnails\Mount382.jpg.</summary>
		public static Bitmap GetThumbnail(long mountNum,string patFolder){
			Meth.NoCheckMiddleTierRole();
			if(Api.ImagesArea.ImageFiles.IsOn) {//READS-IMAGES
				return Api.ImagesArea.ImageFiles.GetSmallPicture(0,mountNum,0,"","","");
			}
			//Create Thumbnails folder if it does not already exist for this patient folder.
			string pathThumbnails=Path.Combine(patFolder,"Thumbnails");
			if(PrefC.AtoZfolderUsed==DataStorageType.LocalAtoZ && !Directory.Exists(pathThumbnails)) {
				try {
					Directory.CreateDirectory(pathThumbnails);
				} 
				catch{
					return Documents.NoAvailablePhoto();
				}
			}
			string fileName="Mount"+mountNum.ToString()+".jpg";
			string fileNameFull=Path.Combine(patFolder,"Thumbnails",fileName);
			//Use the existing thumbnail if it already exists
			//(no way currently to check how old it is)
			Bitmap bitmap=null;
			if(PrefC.AtoZfolderUsed==DataStorageType.LocalAtoZ && File.Exists(fileNameFull)) {
				try {
					bitmap=PictureFile.Open(fileNameFull);
				}
				catch {
					try {
						File.Delete(fileNameFull); //File may be invalid, corrupted, or unavailable. This was a bug in previous versions.
					}
					catch {
						//we tried our best, and it just wasn't good enough
						return Documents.NoAvailablePhoto();
					}
				}
				//a copy, which needs the file's bytes no longer
				if(bitmap!=null) {
					Bitmap bitmap2=new Bitmap(bitmap);
					bitmap?.Dispose();
					return bitmap2;
				}
			}
			//Unlike documents, this method never creates a missing thumbnail because that would cause delays.
			//Creation happens in ControlImageDisplay.CreateMountThumbnail().
			return Documents.NoAvailablePhoto();
		}

		///<summary>Replaces </summary>
		public static string ReplaceMount(string stringOriginal,Mount mount,EmailType emailType=EmailType.Regular,bool isLast=true) {
			if(mount==null) {
				return stringOriginal;
			}
			StringBuilder stringBuilder=new StringBuilder(stringOriginal);
			ReplaceTags.ReplaceOneTag(stringBuilder,"[MountDate]",mount.DateCreated.ToShortDateString(),emailType);
			ReplaceTags.ReplaceOneTag(stringBuilder,"[MountDescript]",mount.Description,emailType);
			ReplaceTags.ReplaceOneTag(stringBuilder,"[MountProv]",Providers.GetFormalName(mount.ProvNum),emailType);
			return ReplaceTags.Finish(stringBuilder.ToString(),isLast);
		}


	}
}