using System;
using System.Collections.Generic;
using System.Linq;
using System.Data;
using System.Reflection;
using System.Text;

namespace OpenPmsDentalBusiness{
	///<summary></summary>
	public class EhrLabImages{
		///<summary></summary>
		public static List<EhrLabImage> Refresh(long ehrLabNum) {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				return Meth.GetObject<List<EhrLabImage>>(MethodBase.GetCurrentMethod(),ehrLabNum);
			}
			if(Api.ApiRouting.IsReadRouted(Api.ApiArea.Clinical)) {//READS-EHR, part 8
				return Api.Rows.ApiRows.List<EhrLabImage>(new Api.Rows.EhrLabImageFilter { EhrLabNum=ehrLabNum }).Where(x => x.DocNum>0).OrderBy(x => x.EhrLabImageNum).ToList();
			}
			string command="SELECT * FROM ehrlabimage WHERE EhrLabNum = "+POut.Long(ehrLabNum)+" AND DocNum > 0";
			return Crud.EhrLabImageCrud.SelectMany(command);
		}

		///<summary>Returns true if a row containing the given EhrLabNum and DocNum==-1 is found.  Otherwise returns false.</summary>
		public static bool IsWaitingForImages(long ehrLabNum) {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				return Meth.GetBool(MethodBase.GetCurrentMethod(),ehrLabNum);
			}
			if(Api.ApiRouting.IsReadRouted(Api.ApiArea.Clinical)) {//READS-EHR, part 8
				return Api.Rows.ApiRows.List<EhrLabImage>(new Api.Rows.EhrLabImageFilter { EhrLabNum=ehrLabNum }).Any(x => x.DocNum==-1);
			}
			string command="SELECT * FROM ehrlabimage WHERE EhrLabNum = "+POut.Long(ehrLabNum)+" AND DocNum = -1";
			return Crud.EhrLabImageCrud.SelectOne(command)!=null;
		}

		///<summary>EhrLab first EhrLab which this docNum is attached to. Or returns null if docNum is not attached to any EhrLabs.</summary>
		public static EhrLab GetFirstLabForDocNum(long docNum) {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				return Meth.GetObject<EhrLab>(MethodBase.GetCurrentMethod(),docNum);
			}
			//Get first EhrLabImage that has this docNum attached.
			string command="SELECT * FROM ehrlabimage WHERE DocNum = "+POut.Long(docNum)+" LIMIT 1";
			EhrLabImage labImage=Crud.EhrLabImageCrud.SelectOne(command);
			if(labImage==null) { //Not found so return
				return null;
			}
			//Get the EhrLab which this labImage is attached to
			command="SELECT * FROM ehrlab WHERE EhrLabNum = "+POut.Long(labImage.EhrLabNum);
			return Crud.EhrLabCrud.SelectOne(labImage.EhrLabNum);
		}

		///<summary>Create an entry per each docNum in the list. If setting isWaiting flag to true then create a row containing the given EhrLabNum and DocNum==-1.  Otherwise omit such a row.
		///isWaitingShown and docNumsShown: what the window showed. Through the OpenPMS API an image that somebody else attached or detached meanwhile stays so.</summary>
		public static void InsertAllForLabNum(long ehrLabNum,bool isWaiting,List<long> docNums,bool isWaitingShown,List<long> docNumsShown) {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				Meth.GetVoid(MethodBase.GetCurrentMethod(),ehrLabNum,isWaiting,docNums,isWaitingShown,docNumsShown);
				return;
			}
			if(Api.Clinical.ClinicalCalls.IsRouted()) {//MA-ROUTE-CHART
				Api.Clinical.LabSaves.SetImages(ehrLabNum,isWaiting,docNums,isWaitingShown,docNumsShown,() => (IsWaitingForImages(ehrLabNum),Refresh(ehrLabNum).Select(x => x.DocNum)));
				return;
			}
			//Delete existing rows for this EhrLabNum.
			DeleteForLab(ehrLabNum);
			//Create the waiting flag if necessary
			if(isWaiting) {
				EhrLabImage labImage=new EhrLabImage();
				labImage.EhrLabNum=ehrLabNum;
				labImage.DocNum=-1;
				Insert(labImage);
			}
			//Create the rest of the links
			for(int i=0;i<docNums.Count;i++) {
				EhrLabImage labImage=new EhrLabImage();
				labImage.EhrLabNum=ehrLabNum;
				labImage.DocNum=docNums[i];
				Insert(labImage);
			}
		}

		///<summary>How many of the order's images are documents of this patient.</summary>
		public static int GetCountForPatient(long ehrLabNum,long patNum) {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				return Meth.GetInt(MethodBase.GetCurrentMethod(),ehrLabNum,patNum);
			}
			string command="SELECT COUNT(*) FROM ehrlabimage INNER JOIN document ON document.DocNum=ehrlabimage.DocNum "
				+"WHERE ehrlabimage.EhrLabNum="+POut.Long(ehrLabNum)+" AND document.PatNum="+POut.Long(patNum);
			return PIn.Int(Db.GetCount(command));
		}

		///<summary>Delete all rows for a given EhrLabNum.</summary>
		public static void DeleteForLab(long ehrLabNum) {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				Meth.GetVoid(MethodBase.GetCurrentMethod(),ehrLabNum);
				return;
			}
			//Delete existing rows for this EhrLabNum.
			string cmd="DELETE FROM ehrlabimage WHERE EhrLabNum = "+POut.Long(ehrLabNum);
			Db.NonQ(cmd);			
		}

		///<summary>From local list. Returns true if EhrLabImage is found. Otherwise returns false.</summary>
		public static bool GetDocNumExistsInList(long ehrLabNum,long docNum,List<EhrLabImage> listImages) {
			Meth.NoCheckMiddleTierRole();
			return GetFromList(ehrLabNum,docNum,listImages)!=null;
		}

		///<summary>From local list. Returns EhrLabImage if found. Returns null if not found.</summary>
		public static EhrLabImage GetFromList(long ehrLabNum,long docNum,List<EhrLabImage> listImages) {
			Meth.NoCheckMiddleTierRole();
			for(int i=0;i<listImages.Count;i++) {
				if(listImages[i].DocNum==docNum && listImages[i].EhrLabNum==ehrLabNum) {
					return listImages[i];
				}
			}
			return null;
		}

		///<summary></summary>
		public static long Insert(EhrLabImage ehrLabImage) {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				ehrLabImage.EhrLabImageNum=Meth.GetLong(MethodBase.GetCurrentMethod(),ehrLabImage);
				return ehrLabImage.EhrLabImageNum;
			}
			return Crud.EhrLabImageCrud.Insert(ehrLabImage);
		}

		/*
		Only pull out the methods below as you need them.  Otherwise, leave them commented out.

		 * ///<summary>Gets one EhrLabImage from the db.</summary>
		public static EhrLabImage GetOne(long ehrLabImageNum){
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT){
				return Meth.GetObject<EhrLabImage>(MethodBase.GetCurrentMethod(),ehrLabImageNum);
			}
			return Crud.EhrLabImageCrud.SelectOne(ehrLabImageNum);
		}



		///<summary></summary>
		public static void Update(EhrLabImage ehrLabImage){
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT){
				Meth.GetVoid(MethodBase.GetCurrentMethod(),ehrLabImage);
				return;
			}
			Crud.EhrLabImageCrud.Update(ehrLabImage);
		}


		*/
	}
}