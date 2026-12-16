// FB-4c (docs/specs/fb4-revisions.md, section 4.1): what Attach Images shows. The patient's pictures each on its own, also one that sits in a
// mount (a mount is never attached whole: owner, 2026-12-16), grouped under their folders in the folders' order, newest first in each folder,
// each with its date and its tooth numbers (the mount position's when the picture has none; the description when neither has any). Only the
// folders chosen for claims (ClaimAttachImageCats; none chosen: every folder) and only files the window may attach. No database, no window:
// the caller gives the rows and the rules.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;

namespace OpenPmsDentalBusiness {
	///<summary>One picture as Attach Images shows it.</summary>
	public class ClaimAttachPicture {
		public Document Document=null!;
		///<summary>The date, as a person reads it.</summary>
		public string DateText="";
		///<summary>The tooth numbers in the practice's numbering, or the description when there are none; "" when neither.</summary>
		public string TeethText="";
		///<summary>True when TeethText is tooth numbers, false when it is the description.</summary>
		public bool HasTeeth;
		///<summary>Under the picture: the date, then the tooth numbers or the description.</summary>
		public string Caption => TeethText=="" ? DateText : DateText+"\r\n"+TeethText;
	}

	///<summary>A folder and its pictures, newest first.</summary>
	public class ClaimAttachPictureGroup {
		///<summary>0 for documents whose folder is not among the folders given.</summary>
		public long DefNum;
		public string FolderName="";
		public List<ClaimAttachPicture> ListPictures=new List<ClaimAttachPicture>();
	}

	public static class ClaimAttachPictures {
		///<summary>The groups to show. listDefsFolders: the image folders in their order (hidden ones too: a picture keeps its folder). listChosen:
		///the folders chosen for claims, none for all. dictMountItems: the mount positions of pictures in mounts, by MountItemNum. isAttachable:
		///whether the window may attach the file (its name). formatDate and formatTeeth: as a person reads them (the caller's culture and numbering).
		///A folder with no picture is left out; pictures whose folder is not given come last, under folderNameOther.</summary>
		public static List<ClaimAttachPictureGroup> Build(IEnumerable<Document> documents,IReadOnlyList<Def> listDefsFolders,IReadOnlyCollection<long> listChosen,
			IReadOnlyDictionary<long,MountItem> dictMountItems,Func<string,bool> isAttachable,Func<DateTime,string> formatDate,Func<string,string> formatTeeth,
			string folderNameOther)
		{
			Dictionary<long,int> dictOrder=new Dictionary<long,int>();
			for(int i=0;i<listDefsFolders.Count;i++) {
				dictOrder[listDefsFolders[i].DefNum]=i;
			}
			List<ClaimAttachPictureGroup> listGroups=new List<ClaimAttachPictureGroup>();
			IEnumerable<IGrouping<long,Document>> groupings=documents
				.Where(x => !string.IsNullOrEmpty(x.FileName) && isAttachable(x.FileName))
				.Where(x => ClaimAttachImageCats.IsShown(x.DocCategory,listChosen))
				.GroupBy(x => dictOrder.ContainsKey(x.DocCategory) ? x.DocCategory : 0)
				.OrderBy(x => x.Key==0 ? int.MaxValue : dictOrder[x.Key]);
			foreach(IGrouping<long,Document> grouping in groupings) {
				ClaimAttachPictureGroup group=new ClaimAttachPictureGroup();
				group.DefNum=grouping.Key;
				group.FolderName=grouping.Key==0 ? folderNameOther : listDefsFolders[dictOrder[grouping.Key]].ItemName;
				foreach(Document document in grouping.OrderByDescending(x => x.DateCreated).ThenByDescending(x => x.DocNum)) {
					group.ListPictures.Add(MakePicture(document,dictMountItems,formatDate,formatTeeth));
				}
				listGroups.Add(group);
			}
			return listGroups;
		}

		private static ClaimAttachPicture MakePicture(Document document,IReadOnlyDictionary<long,MountItem> dictMountItems,Func<DateTime,string> formatDate,
			Func<string,string> formatTeeth)
		{
			ClaimAttachPicture picture=new ClaimAttachPicture();
			picture.Document=document;
			picture.DateText=formatDate(document.DateCreated);
			string toothNumbers=document.ToothNumbers??"";
			if(toothNumbers.Trim()=="" && document.MountItemNum>0 && dictMountItems.TryGetValue(document.MountItemNum,out MountItem? mountItem)) {
				toothNumbers=mountItem.ToothNumbers??"";
			}
			if(toothNumbers.Trim()!="") {
				picture.TeethText=formatTeeth(toothNumbers);
				picture.HasTeeth=picture.TeethText!="";
			}
			if(!picture.HasTeeth) {
				picture.TeethText=(document.Description??"").Trim();
			}
			return picture;
		}
	}
}
