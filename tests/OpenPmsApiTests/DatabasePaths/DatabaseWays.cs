// ONE-PATH (docs/specs/one-path-plan.md): what the program can reach from its start, and who there still calls a method that asks the database.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;

namespace OpenPmsApi.Tests.DatabasePaths {
	///<summary>A call through a base class or an interface reaches the types that something makes; a control in a field of a window counts as made with it. What is only found by its name (reflection, a
	///plug-in) is not seen.</summary>
	internal sealed class DatabaseWays {
		private readonly ProgramCode _programCode;
		///<summary>The methods that open a connection.</summary>
		private readonly HashSet<string> _hashSetEnds;
		private readonly Queue<CodeMethod> _queue=new Queue<CodeMethod>();
		private readonly Dictionary<CodeMethod,HashSet<CodeMethod>> _dictCallers=new Dictionary<CodeMethod,HashSet<CodeMethod>>();
		private readonly Dictionary<string,(CodeCall call,HashSet<CodeMethod> hashSetCallers)> _dictVirtualCalls=new Dictionary<string,(CodeCall,HashSet<CodeMethod>)>(StringComparer.Ordinal);

		public DatabaseWays(ProgramCode programCode,IEnumerable<string> enumerableEnds) {
			_programCode=programCode;
			_hashSetEnds=enumerableEnds.ToHashSet(StringComparer.Ordinal);
		}

		public void ReachFrom(string fullName) {
			CodeMethod start=_programCode.ListMethods.Single(x => x.FullName==fullName);
			start.IsReached=true;
			_queue.Enqueue(start);
			while(_queue.Count>0) {
				CodeMethod method=_queue.Dequeue();
				if(_hashSetEnds.Contains(method.FullName)) {
					continue;
				}
				ReachStart(method.Type,method);
				method.ListCalls.ForEach(x => FollowCall(method,x));
			}
		}

		private void FollowCall(CodeMethod caller,CodeCall call) {
			if(call.TypeMade!=null) {
				Make(call.TypeMade,caller);
			}
			if(call.Kind==CodeCallKind.TypeOf) {
				return;
			}
			if(call.Method!=null && !call.Method.IsAbstract) {
				Reach(call.Method,caller);
			}
			CodeType? typeCalled=call.Method?.Type??_programCode.FindType(call.TypeName);
			if((call.Kind!=CodeCallKind.CallVirtual && call.Kind!=CodeCallKind.Delegate) || typeCalled==null || call.Method?.IsVirtual==false) {
				return;
			}
			string key=call.TypeName+"."+call.Name+"/"+call.CountParameters;
			if(!_dictVirtualCalls.TryGetValue(key,out (CodeCall call,HashSet<CodeMethod> hashSetCallers) virtualCall)) {
				virtualCall=(call,new HashSet<CodeMethod>());
				_dictVirtualCalls.Add(key,virtualCall);
			}
			if(virtualCall.hashSetCallers.Add(caller)) {
				foreach(CodeType type in GetWithDerived(typeCalled).Where(x => x.IsMade)) {
					ReachOverride(caller,call,type);
				}
			}
		}

		private void Reach(CodeMethod method,CodeMethod caller) {
			if(!_dictCallers.TryGetValue(method,out HashSet<CodeMethod>? hashSetCallers)) {
				hashSetCallers=new HashSet<CodeMethod>();
				_dictCallers.Add(method,hashSetCallers);
			}
			hashSetCallers.Add(caller);
			if(!method.IsReached) {
				method.IsReached=true;
				_queue.Enqueue(method);
			}
		}

		///<summary>The static constructor.</summary>
		private void ReachStart(CodeType type,CodeMethod caller) {
			CodeMethod? method=type.ListMethods.FirstOrDefault(x => x.Name==".cctor");
			if(method!=null) {
				Reach(method,caller);
			}
		}

		private void Make(CodeType typeMade,CodeMethod maker) {
			foreach(CodeType type in _programCode.GetWithBases(typeMade).TakeWhile(x => !x.IsMade).ToList()) {
				type.IsMade=true;
				ReachStart(type,maker);
				foreach(CodeMethod method in type.ListMethods.Where(x => x.IsVirtual && !x.IsAbstract && !IsOfProgram(x))) {
					Reach(method,maker);//.NET calls it: OnLoad, Dispose, an interface of its own
				}
				if(type.IsUi) {
					foreach(CodeType typeOfField in type.ListFieldTypes.Select(_programCode.FindType).OfType<CodeType>().Where(x => x.IsUi && x.Outer==null).ToList()) {
						Make(typeOfField,maker);
					}
				}
				foreach((CodeCall call,HashSet<CodeMethod> hashSetCallers) in _dictVirtualCalls.Values.ToList()) {
					foreach(CodeMethod caller in hashSetCallers.ToList()) {
						ReachOverride(caller,call,type);
					}
				}
			}
		}

		///<summary>The method overrides one of the program, or belongs to an interface of the program: then a call in the program says when it runs.</summary>
		private bool IsOfProgram(CodeMethod method) {
			return _programCode.GetWithBases(_programCode.FindType(method.Type.Base)).Any(x => x.ListMethods.Exists(y => y.IsVirtual && y.Name==method.Name && y.CountParameters==method.CountParameters))
				|| _programCode.GetInterfaces(method.Type).Select(_programCode.FindType).OfType<CodeType>().Any(x => x.ListMethods.Exists(y => IsNamed(method,y.Name) && y.CountParameters==method.CountParameters));
		}

		///<summary>By itself, or for one interface alone ("IDisposable.Dispose").</summary>
		private static bool IsNamed(CodeMethod method,string name) {
			return method.Name==name || method.Name.EndsWith("."+name,StringComparison.Ordinal);
		}

		private void ReachOverride(CodeMethod caller,CodeCall call,CodeType typeMade) {
			if(!Is(typeMade,call.TypeName) && (call.Method==null || !Is(typeMade,call.Method.Type.Name))) {
				return;
			}
			CodeMethod? method=_programCode.GetWithBases(typeMade).Select(x => x.ListMethods.Find(y => y.IsVirtual && !y.IsAbstract && y.CountParameters==call.CountParameters && IsNamed(y,call.Name)))
				.FirstOrDefault(x => x!=null);
			if(method!=null) {
				Reach(method,caller);
			}
		}

		private bool Is(CodeType type,string name) {
			return _programCode.GetWithBases(type).Any(x => x.Name==name) || _programCode.GetInterfaces(type).Contains(name);
		}

		private static IEnumerable<CodeType> GetWithDerived(CodeType typeTop) {
			HashSet<CodeType> hashSetSeen=new HashSet<CodeType> { typeTop };
			Stack<CodeType> stack=new Stack<CodeType>(hashSetSeen);
			while(stack.Count>0) {
				CodeType type=stack.Pop();
				yield return type;
				foreach(CodeType typeDerived in type.ListDerived.Where(hashSetSeen.Add)) {
					stack.Push(typeDerived);
				}
			}
		}

		///<summary>Class.Method of who calls, and of the method that asks the database: every such call that can still run.</summary>
		public List<(string caller,string asker)> GetCallsOfAskers() {
			HashSet<CodeMethod> hashSetConnection=_programCode.ListMethods.Where(x => x.IsReached && _hashSetEnds.Contains(x.FullName)).ToHashSet();
			HashSet<CodeMethod> hashSetAskers=new HashSet<CodeMethod>();
			Stack<CodeMethod> stack=new Stack<CodeMethod>(hashSetConnection);
			while(stack.Count>0) {
				foreach(CodeMethod caller in _dictCallers.GetValueOrDefault(stack.Pop())??new HashSet<CodeMethod>()) {
					if(!IsOfConnection(caller.Type.Name)) {
						hashSetAskers.Add(caller);
					}
					else if(hashSetConnection.Add(caller)) {
						stack.Push(caller);
					}
				}
			}
			return hashSetAskers.SelectMany(x => (_dictCallers.GetValueOrDefault(x)??new HashSet<CodeMethod>()).Where(y => !hashSetAskers.Contains(y) && !hashSetConnection.Contains(y))
				.Select(y => (y.GetShortName(),x.GetShortName()))).Distinct().ToList();
		}

		///<summary>What every question goes through on its way to the connection.</summary>
		private static bool IsOfConnection(string typeName) {
			return typeName.StartsWith("DataConnectionBase.",StringComparison.Ordinal) || typeName.StartsWith("OpenPmsDentalBusiness.Crud.",StringComparison.Ordinal)
				|| typeName.Split('/')[0]=="OpenPmsDentalBusiness.Db" || typeName.StartsWith("OpenPmsDentalBusiness.DataCore",StringComparison.Ordinal);
		}
	}
}
