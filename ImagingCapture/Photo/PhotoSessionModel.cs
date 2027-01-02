// This file is part of the open source dental practice management software derived from Open Dental.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using OpenPmsDentalBusiness;

namespace ImagingCapture.Photo {
	///<summary>One slot of a photo mount in a camera session (IMG-P4b): the mount item, its guide (mountitemguide) and whether it holds a photo.
	///</summary>
	public sealed class PhotoSlot {
		public long MountItemNum { get; set; }
		public int ItemOrder { get; set; }
		public int Xpos { get; set; }
		public int Ypos { get; set; }
		public int Width { get; set; }
		public int Height { get; set; }
		public int RotateOnAcquire { get; set; }
		///<summary>Universal tooth numbers as stored, "" for none.</summary>
		public string ToothNumbers { get; set; }="";
		///<summary>What to shoot, for example "Upper occlusal"; "" when the slot has no guide text.</summary>
		public string GuideLabel { get; set; }="";
		public bool IsMirror { get; set; }
		public MountSlotKind SlotKind { get; set; }
		///<summary>True when a document is in the slot.</summary>
		public bool IsFilled { get; set; }

		///<summary>The guide text, or "Slot N" when the slot has none.</summary>
		public string GetLabel() {
			return GuideLabel!="" ? GuideLabel : "Slot "+ItemOrder.ToString(CultureInfo.InvariantCulture);
		}
	}

	///<summary>A photo saved in this session (IMG-P4b-2): what the right-click menu and Ctrl+Z act on.</summary>
	public sealed class PhotoShot {
		public long DocNum { get; set; }
		///<summary>0 for a quick photo.</summary>
		public long MountItemNum { get; set; }
		///<summary>The slot's index in the model's ListSlots, -1 for a quick photo.</summary>
		public int IdxSlot { get; set; }=-1;
		public string GuideLabel { get; set; }="";
		///<summary>A video (IMG-P4c) rather than a photo.</summary>
		public bool IsVideo { get; set; }
	}

	///<summary>Where and how the next photo is saved: the slot (MountItemNum 0 for a quick photo, which stays unmounted), saved flipped for a
	///mirror shot or a mount that flips on acquire, the slot's rotation and teeth.</summary>
	public sealed class PhotoShotPlan {
		public long MountItemNum { get; set; }
		///<summary>The slot's index in the model's ListSlots, -1 for a quick photo.</summary>
		public int IdxSlot { get; set; }=-1;
		public bool IsFlipped { get; set; }
		public int DegreesRotated { get; set; }
		public string ToothNumbers { get; set; }="";
		public string GuideLabel { get; set; }="";
		///<summary>When the photo was taken, set on the document; MinValue keeps the time of saving (a photo saved at once). A photo filed later
		///from the unsaved photos keeps the time it was taken.</summary>
		public DateTime DateTimeTaken { get; set; }=DateTime.MinValue;
		///<summary>MA-ROUTE-IMAGES: the mount of MountItemNum, and the key the photo is filed by, once for good; Empty: a new one.</summary>
		public long MountNum { get; set; }
		public Guid CaptureKey { get; set; }
		///<summary>The earlier photo of the same view, which lay over the live picture; 0 for none (CaptureToFile.ViewOfDocNum).</summary>
		public long ViewOfDocNum { get; set; }
		///<summary>The slot's number in the session (PhotoSlot.MountItemNum), also of one that is no slot of a mount: below 0.</summary>
		public long SlotNum { get; set; }
		///<summary>A person files it now, from the unsaved photos (CaptureToFile.IsByPerson).</summary>
		public bool IsByPerson { get; set; }
	}

	///<summary>The pure logic of a camera session (owner imaging design, camera and video, section 2): which slot the next photo fills, skipping
	///forward and back, choosing a slot by a click, and advancing after each saved photo. A photo mount is filled in ItemOrder; a quick-photos
	///session has no mount and saves every photo unmounted. Radiograph slots are never filled (design: photos never land in an X-ray slot).
	///No database and no camera.</summary>
	public sealed class PhotoSessionModel {
		private readonly List<PhotoSlot> _listSlots;
		private readonly bool _isFlipOnAcquire;
		private readonly List<PhotoShot> _listShots=new List<PhotoShot>();
		///<summary>The teeth the user set for the next photo (T), or null for the slot's own. A slot's override ends when the next slot changes;
		///quick photos keep it until it is set again.</summary>
		private string _teethNext;

		///<summary>A photo mount: listSlots are its photo slots in any order (sorted here by ItemOrder). isFlipOnAcquire: the mount's flag.</summary>
		public PhotoSessionModel(IEnumerable<PhotoSlot> listSlots,bool isFlipOnAcquire) {
			_listSlots=(listSlots??Enumerable.Empty<PhotoSlot>()).Where(x => x!=null && x.SlotKind!=MountSlotKind.Radiograph)
				.OrderBy(x => x.ItemOrder).ToList();
			_isFlipOnAcquire=isFlipOnAcquire;
			IsQuickPhotos=false;
			IdxNext=GetNextEmpty(-1);
		}

		private PhotoSessionModel() {
			_listSlots=new List<PhotoSlot>();
			IsQuickPhotos=true;
			IdxNext=-1;
		}

		///<summary>Views that are taken one after the other without a mount: slots of this session alone, with numbers below 0. Each photo is saved unmounted.</summary>
		public static PhotoSessionModel CreateViews(IEnumerable<PhotoSlot> listSlots) {
			return new PhotoSessionModel(listSlots,isFlipOnAcquire:false);
		}

		///<summary>A session without a mount: each photo is saved unmounted.</summary>
		public static PhotoSessionModel CreateQuickPhotos() {
			return new PhotoSessionModel();
		}

		public bool IsQuickPhotos { get; }
		public IReadOnlyList<PhotoSlot> ListSlots => _listSlots;
		///<summary>The slot the next photo fills, -1 when none (quick photos, or every slot is filled).</summary>
		public int IdxNext { get; private set; }
		public PhotoSlot SlotNext => IdxNext>=0 ? _listSlots[IdxNext] : null;
		///<summary>True when the next photo is saved flipped: a mirror slot, or a mount that flips on acquire. The live picture is shown the same
		///way, so what you see is what is saved.</summary>
		public bool IsNextFlipped => SlotNext!=null && (SlotNext.IsMirror || _isFlipOnAcquire);
		///<summary>Photos saved in this session (a retaken or deleted one still counts: it was saved).</summary>
		public int CountSaved { get; private set; }
		///<summary>The photos of this session still in it, oldest first.</summary>
		public IReadOnlyList<PhotoShot> ListShots => _listShots;
		public PhotoShot ShotLast => _listShots.Count>0 ? _listShots[_listShots.Count-1] : null;

		///<summary>The teeth the next photo gets: those set with T, else the next slot's.</summary>
		public string GetTeethNext() {
			if(_teethNext!=null) {
				return _teethNext;
			}
			return SlotNext?.ToothNumbers??"";
		}

		///<summary>T: the teeth of the next photo. null goes back to the slot's own.</summary>
		public void SetTeethNext(string toothNumbers) {
			_teethNext=toothNumbers;
		}

		private void SetIdxNext(int idx) {
			if(idx!=IdxNext && !IsQuickPhotos) {
				_teethNext=null;
			}
			IdxNext=idx;
		}

		///<summary>True for a photo mount whose photo slots are all filled: nothing more to take.</summary>
		public bool IsComplete => !IsQuickPhotos && IdxNext==-1;

		public int CountFilled => _listSlots.Count(x => x.IsFilled);

		///<summary>The next empty slot after the next one, wrapping round; the empty slot stays empty. False when there is no other empty slot.
		///</summary>
		public bool SkipForward() {
			if(IdxNext<0) {
				return false;
			}
			int idx=GetNextEmpty(IdxNext);
			if(idx<0 || idx==IdxNext) {
				return false;
			}
			SetIdxNext(idx);
			return true;
		}

		///<summary>The empty slot before the next one, wrapping round. False when there is no other empty slot.</summary>
		public bool SkipBack() {
			if(IdxNext<0) {
				return false;
			}
			for(int step=1;step<_listSlots.Count;step++) {
				int idx=(IdxNext-step+_listSlots.Count)%_listSlots.Count;
				if(!_listSlots[idx].IsFilled) {
					SetIdxNext(idx);
					return true;
				}
			}
			return false;
		}

		///<summary>Makes the slot with this index the next one (a click on the mount). False for a filled slot or a bad index.</summary>
		public bool SelectSlot(int idx) {
			if(idx<0 || idx>=_listSlots.Count || _listSlots[idx].IsFilled) {
				return false;
			}
			SetIdxNext(idx);
			return true;
		}

		///<summary>The plan of the next photo; null when a photo mount is complete. teethQuick: the teeth of a quick photo.</summary>
		public PhotoShotPlan PlanShot(string teethQuick=null) {
			if(IsQuickPhotos) {
				return new PhotoShotPlan { MountItemNum=0,IdxSlot=-1,IsFlipped=false,DegreesRotated=0,ToothNumbers=teethQuick??_teethNext??"" };
			}
			PhotoSlot slot=SlotNext;
			if(slot==null) {
				return null;
			}
			return new PhotoShotPlan {
				MountItemNum=Math.Max(0,slot.MountItemNum),
				SlotNum=slot.MountItemNum,
				IdxSlot=IdxNext,
				IsFlipped=slot.IsMirror || _isFlipOnAcquire,
				DegreesRotated=slot.RotateOnAcquire,
				ToothNumbers=_teethNext??slot.ToothNumbers??"",
				GuideLabel=slot.GuideLabel??"",
			};
		}

		///<summary>After the photo of plan was saved: its slot is filled and the next empty slot after it becomes the next one.</summary>
		///<summary>A video of this session (IMG-P4c): saved unmounted, listed with the photos so the right-click menu and the end of the session
		///see it.</summary>
		public void AddVideo(long docNum) {
			CountSaved++;
			_listShots.Add(new PhotoShot { DocNum=docNum,MountItemNum=0,IdxSlot=-1,GuideLabel=VideoLabel,IsVideo=true });
		}

		public const string VideoLabel="Video";

		public void MarkSaved(PhotoShotPlan plan,long docNum=0) {
			if(plan==null) {
				throw new ArgumentNullException(nameof(plan));
			}
			CountSaved++;
			_listShots.Add(new PhotoShot { DocNum=docNum,MountItemNum=plan.MountItemNum,IdxSlot=plan.IdxSlot,GuideLabel=plan.GuideLabel??"" });
			if(IsQuickPhotos || plan.IdxSlot<0 || plan.IdxSlot>=_listSlots.Count) {
				return;
			}
			_listSlots[plan.IdxSlot].IsFilled=true;
			SetIdxNext(GetNextEmpty(plan.IdxSlot));
		}

		///<summary>The shot of this session in a slot, or null.</summary>
		public PhotoShot GetShotInSlot(int idxSlot) {
			return _listShots.LastOrDefault(x => x.IdxSlot==idxSlot && idxSlot>=0);
		}

		///<summary>After a retake moved shot's photo out of its slot (or a delete removed it): the shot leaves the session's list and its slot is
		///empty again and the next one, so the next photo fills it. A quick photo just leaves the list.</summary>
		public void RemoveShot(PhotoShot shot) {
			if(shot==null || !_listShots.Remove(shot)) {
				return;
			}
			if(IsQuickPhotos || shot.IdxSlot<0 || shot.IdxSlot>=_listSlots.Count) {
				return;
			}
			_listSlots[shot.IdxSlot].IsFilled=false;
			SetIdxNext(shot.IdxSlot);
		}

		///<summary>A photo that was counted as taken is not in the chart, or not in its slot: the slot is empty again. Whoever has gone on stays where they are; the slot comes up by itself when the others are
		///filled.</summary>
		public void TakeBack(PhotoShot shot) {
			if(shot==null || !_listShots.Remove(shot)) {
				return;
			}
			CountSaved--;
			if(IsQuickPhotos || shot.IdxSlot<0 || shot.IdxSlot>=_listSlots.Count) {
				return;
			}
			_listSlots[shot.IdxSlot].IsFilled=false;
			if(IdxNext<0) {
				SetIdxNext(shot.IdxSlot);
			}
		}

		///<summary>The first empty slot after idxFrom, wrapping round to idxFrom itself; -1 when every slot is filled.</summary>
		private int GetNextEmpty(int idxFrom) {
			if(_listSlots.Count==0) {
				return -1;
			}
			for(int step=1;step<=_listSlots.Count;step++) {
				int idx=((idxFrom<0 ? -1 : idxFrom)+step)%_listSlots.Count;
				if(!_listSlots[idx].IsFilled) {
					return idx;
				}
			}
			return -1;
		}

		///<summary>The line over the live picture: "Next: Upper occlusal", then "Mirror shot, saved flipped" and the teeth; or why there is none.
		///</summary>
		public string GetGuideText(Func<string,string> funcDisplayTeeth=null) {
			if(IsQuickPhotos) {
				string teethQuick=_teethNext??"";
				return "Quick photos: each photo is saved unmounted"+(teethQuick=="" ? "." : ", teeth "
					+(funcDisplayTeeth==null ? teethQuick : funcDisplayTeeth(teethQuick))+".");
			}
			PhotoSlot slot=SlotNext;
			if(slot==null) {
				return "Every slot is filled. End the session (Esc).";
			}
			List<string> listParts=new List<string>();
			if(slot.IsMirror) {
				listParts.Add("mirror shot, saved flipped");
			}
			else if(_isFlipOnAcquire) {
				listParts.Add("saved flipped, as the mount flips on acquire");
			}
			if(slot.RotateOnAcquire!=0) {
				listParts.Add("rotated "+slot.RotateOnAcquire.ToString(CultureInfo.InvariantCulture)+" degrees");
			}
			string teeth=GetTeethNext();
			if(teeth!="") {
				listParts.Add("teeth "+(funcDisplayTeeth==null ? teeth : funcDisplayTeeth(teeth)));
			}
			string text="Next: "+slot.GetLabel();
			if(listParts.Count>0) {
				text+=" ("+string.Join(", ",listParts)+")";
			}
			return text;
		}

		///<summary>"2 of 5 taken" for a mount, "3 photos saved" for quick photos.</summary>
		public string GetProgressText() {
			if(IsQuickPhotos) {
				return CountSaved==1 ? "1 photo saved" : CountSaved.ToString(CultureInfo.InvariantCulture)+" photos saved";
			}
			return CountFilled.ToString(CultureInfo.InvariantCulture)+" of "+_listSlots.Count.ToString(CultureInfo.InvariantCulture)+" taken";
		}

		///<summary>The photo slots of a mount: its slots (not the text item, not unmounted items) whose guide has a photo kind, with their guides and
		///whether a document is in them. listDocuments: the mount's documents (MountItemNum of each).</summary>
		public static List<PhotoSlot> BuildSlots(IEnumerable<MountItem> listMountItems,IEnumerable<MountItemGuide> listMountItemGuides,
			IEnumerable<Document> listDocuments)
		{
			List<MountItemGuide> listGuides=(listMountItemGuides??Enumerable.Empty<MountItemGuide>()).Where(x => x!=null).ToList();
			HashSet<long> hashSetFilled=new HashSet<long>((listDocuments??Enumerable.Empty<Document>()).Where(x => x!=null && x.MountItemNum!=0)
				.Select(x => x.MountItemNum));
			List<PhotoSlot> listSlots=new List<PhotoSlot>();
			foreach(MountItem mountItem in (listMountItems??Enumerable.Empty<MountItem>()).Where(x => x!=null && x.ItemOrder>0)) {
				MountItemGuide guide=listGuides.FirstOrDefault(x => x.MountItemNum==mountItem.MountItemNum);
				if(guide==null || guide.SlotKind==MountSlotKind.Radiograph) {
					continue;
				}
				listSlots.Add(new PhotoSlot {
					MountItemNum=mountItem.MountItemNum,
					ItemOrder=mountItem.ItemOrder,
					Xpos=mountItem.Xpos,
					Ypos=mountItem.Ypos,
					Width=mountItem.Width,
					Height=mountItem.Height,
					RotateOnAcquire=mountItem.RotateOnAcquire,
					ToothNumbers=mountItem.ToothNumbers??"",
					GuideLabel=(guide.GuideLabel??"").Trim(),
					IsMirror=guide.IsMirror,
					SlotKind=guide.SlotKind,
					IsFilled=hashSetFilled.Contains(mountItem.MountItemNum),
				});
			}
			return listSlots.OrderBy(x => x.ItemOrder).ToList();
		}

		///<summary>True when a mount (by its slots' guides) is a photo mount: at least one slot takes an intraoral or extraoral photo.</summary>
		public static bool IsPhotoMount(IEnumerable<MountItemGuide> listMountItemGuides) {
			return (listMountItemGuides??Enumerable.Empty<MountItemGuide>()).Any(x => x!=null && x.SlotKind!=MountSlotKind.Radiograph);
		}

		///<summary>The same for a mount definition by its slots' guides.</summary>
		public static bool IsPhotoMountDef(IEnumerable<MountItemDefGuide> listMountItemDefGuides) {
			return (listMountItemDefGuides??Enumerable.Empty<MountItemDefGuide>()).Any(x => x!=null && x.SlotKind!=MountSlotKind.Radiograph);
		}
	}
}
