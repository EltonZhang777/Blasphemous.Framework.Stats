using Blasphemous.Framework.Stats.StatsPatching.Beads;
using System;
using System.Collections.Generic;

namespace Blasphemous.Framework.Stats.Tests
{
    /// <summary>
    /// Mechanical world for runtime tests. It stores observations and physical records, executes
    /// scripted receipts, and accepts explicit lifecycle events. It owns no admission, ownership,
    /// normalization, or cleanup policy.
    /// </summary>
    internal sealed class FakeBeadWorld : IBeadWorld
    {
        internal sealed class Target
        {
            internal BeadTargetStatus Status = BeadTargetStatus.Bead;
            internal string CanonicalId;
            internal string InstanceToken;
            internal bool IsEquipped;
            internal string Message;
            internal bool ClassifiedAsBead;
        }

        private sealed class Physical
        {
            internal BeadAttachmentHandle Handle;
            internal bool Present = true;
            internal bool ContributionActive;
            internal bool CleanupRequested;
            internal BeadCleanupStatus LastCleanup = BeadCleanupStatus.Pending;
        }

        private readonly Dictionary<string, Target> _targets = new Dictionary<string, Target>(StringComparer.Ordinal);
        private readonly Dictionary<string, Physical> _physical = new Dictionary<string, Physical>(StringComparer.Ordinal);
        private readonly List<BeadWorldCallback> _callbacks = new List<BeadWorldCallback>();
        private readonly List<BeadNativeCallFact> _nativeFacts = new List<BeadNativeCallFact>();
        private long _nextToken;

        internal readonly List<string> ObservedIds = new List<string>();
        internal readonly List<BeadStatAttachmentRequest> AttachRequests = new List<BeadStatAttachmentRequest>();
        internal readonly List<BeadAttachmentHandle> CleanupRequests = new List<BeadAttachmentHandle>();
        internal readonly List<BeadAttachmentHandle> ObserveCleanupRequests = new List<BeadAttachmentHandle>();
        internal readonly List<string> ObserveAttachmentTokens = new List<string>();
        internal readonly Queue<Func<BeadStatAttachmentRequest, BeadAttachReceipt>> AttachScripts = new Queue<Func<BeadStatAttachmentRequest, BeadAttachReceipt>>();
        internal readonly Queue<Func<BeadAttachmentHandle, BeadCleanupReceipt>> CleanupScripts = new Queue<Func<BeadAttachmentHandle, BeadCleanupReceipt>>();
        internal readonly Queue<Func<BeadAttachmentHandle, BeadCleanupReceipt>> ObserveCleanupScripts = new Queue<Func<BeadAttachmentHandle, BeadCleanupReceipt>>();
        internal bool CleanupImmediately;

        internal Target AddBead(string canonicalId, string token, bool equipped = true, params string[] aliases)
        {
            var target = new Target
            {
                CanonicalId = canonicalId,
                InstanceToken = token,
                IsEquipped = equipped,
                Message = "Scripted live bead.",
                ClassifiedAsBead = true
            };
            _targets[canonicalId] = target;
            foreach (string alias in aliases)
                _targets[alias] = target;
            return target;
        }

        internal void RecreateBead(string canonicalId, string newToken, bool equipped = true)
        {
            Target target = FindCanonical(canonicalId);
            target.InstanceToken = newToken;
            target.IsEquipped = equipped;
        }

        internal void SetEquipped(string canonicalId, bool equipped)
        {
            FindCanonical(canonicalId).IsEquipped = equipped;
        }

        internal Target AddNonBead(string id, string token = "nonbead")
        {
            var target = new Target
            {
                Status = BeadTargetStatus.NonBead,
                CanonicalId = id,
                InstanceToken = token,
                Message = "Scripted non-bead inventory target."
            };
            _targets[id] = target;
            return target;
        }

        internal Target AddMissing(string id, bool classifiedAsBead = false)
        {
            var target = new Target
            {
                Status = BeadTargetStatus.Missing,
                CanonicalId = null,
                InstanceToken = null,
                Message = "Scripted missing inventory target.",
                ClassifiedAsBead = classifiedAsBead
            };
            _targets[id] = target;
            return target;
        }

        internal void RemoveTarget(string canonicalId)
        {
            Target target = _targets[canonicalId];
            var keys = new List<string>();
            foreach (KeyValuePair<string, Target> pair in _targets)
            {
                if (ReferenceEquals(pair.Value, target))
                    keys.Add(pair.Key);
            }
            foreach (string key in keys)
                _targets.Remove(key);
        }

        internal BeadAttachmentHandle HandleFor(BeadStatAttachmentRequest request, string token = null)
        {
            return new BeadAttachmentHandle
            {
                DeclarationId = request.DeclarationId,
                Generation = request.Generation,
                Token = token ?? ("fake:" + (++_nextToken)),
                CanonicalItemId = request.CanonicalItemId,
                TargetToken = request.TargetToken,
                Scope = request.Scope,
                RuleKey = request.RuleKey
            };
        }

        internal BeadAttachmentHandle HandleFor(string token)
        {
            return _physical[token].Handle;
        }

        internal string TokenForScope(string scope)
        {
            foreach (Physical physical in _physical.Values)
            {
                if (physical.Present && physical.Handle.Scope == scope)
                    return physical.Handle.Token;
            }
            return null;
        }

        internal bool IsPresent(string token)
        {
            Physical physical;
            return _physical.TryGetValue(token, out physical) && physical.Present;
        }

        internal bool IsContributing(string token)
        {
            Physical physical;
            return _physical.TryGetValue(token, out physical) && physical.ContributionActive;
        }

        internal void SetContribution(string token, bool active)
        {
            _physical[token].ContributionActive = active;
        }

        /// <summary>
        /// Mechanical external native call: changes the physical contribution and queues the observed
        /// fact, without making any runtime or ownership decision.
        /// </summary>
        internal void NativeCall(string token, bool contributionActive,
            BeadNativeCallKind kind = BeadNativeCallKind.Equip)
        {
            Physical physical = _physical[token];
            if (!physical.Present)
                throw new InvalidOperationException("The native target is not physically present.");
            physical.ContributionActive = contributionActive;
            _nativeFacts.Add(new BeadNativeCallFact
            {
                Token = token,
                Kind = kind,
                ContributionActive = contributionActive
            });
        }

        internal void CompleteDestroy(string token)
        {
            Physical physical = _physical[token];
            physical.Present = false;
            physical.ContributionActive = false;
        }

        internal void LoseAttachment(string token)
        {
            Physical physical = _physical[token];
            physical.Present = false;
            physical.ContributionActive = false;
        }

        /// <summary>
        /// Simulates a native object disappearing while its raw contribution remains installed. This is
        /// a physical observation only: the world cannot undo the residual through a missing object.
        /// </summary>
        internal void LoseAttachmentKeepingContribution(string token)
        {
            _physical[token].Present = false;
        }

        internal void EnqueueCallback(BeadAttachmentHandle handle, BeadCleanupStatus status, string message = "scripted callback")
        {
            _callbacks.Add(new BeadWorldCallback
            {
                DeclarationId = handle.DeclarationId,
                Generation = handle.Generation,
                Token = handle.Token,
                Status = status,
                Message = message
            });
        }

        public BeadTargetObservation ObserveTarget(string requestedId)
        {
            ObservedIds.Add(requestedId);
            Target target;
            if (requestedId == null || !_targets.TryGetValue(requestedId, out target))
            {
                return new BeadTargetObservation
                {
                    Status = BeadTargetStatus.Missing,
                    Message = "No scripted observation."
                };
            }
            return new BeadTargetObservation
            {
                Status = target.Status,
                CanonicalId = target.CanonicalId,
                InstanceToken = target.InstanceToken,
                IsEquipped = target.IsEquipped,
                Message = target.Message,
                ClassifiedAsBead = target.ClassifiedAsBead
            };
        }

        public BeadAttachReceipt AttachStat(BeadStatAttachmentRequest request)
        {
            AttachRequests.Add(request);
            BeadAttachReceipt receipt;
            if (AttachScripts.Count != 0)
            {
                Func<BeadStatAttachmentRequest, BeadAttachReceipt> script = AttachScripts.Dequeue();
                receipt = script(request);
            }
            else
            {
                Target target = FindTarget(request.CanonicalItemId, request.TargetToken);
                if (target == null || target.Status != BeadTargetStatus.Bead)
                {
                    return new BeadAttachReceipt { Status = BeadAttachStatus.Failed, Message = "Scripted target unavailable." };
                }
                receipt = new BeadAttachReceipt
                {
                    Handle = HandleFor(request),
                    Status = target.IsEquipped ? BeadAttachStatus.Effective : BeadAttachStatus.PendingActivation,
                    Message = "Mechanical attach executed."
                };
            }
            if (receipt != null && receipt.Handle != null)
            {
                var physical = new Physical
                {
                    Handle = receipt.Handle,
                    Present = true,
                    ContributionActive = receipt.Status == BeadAttachStatus.Effective
                };
                if (receipt.Handle.Token != null)
                    _physical[receipt.Handle.Token] = physical;
            }
            return receipt;
        }

        public BeadCleanupReceipt Cleanup(BeadAttachmentHandle handle)
        {
            CleanupRequests.Add(handle);
            Physical physical = null;
            bool known = handle != null && handle.Token != null && _physical.TryGetValue(handle.Token, out physical);
            if (CleanupScripts.Count != 0)
            {
                BeadCleanupReceipt scripted = CleanupScripts.Dequeue()(handle);
                if (known && scripted != null)
                {
                    physical.CleanupRequested = true;
                    physical.LastCleanup = scripted.Status;
                    if (scripted.Status == BeadCleanupStatus.Cleaned)
                    {
                        physical.Present = false;
                        physical.ContributionActive = false;
                    }
                    else if (scripted.Status == BeadCleanupStatus.Pending)
                    {
                        physical.ContributionActive = false;
                    }
                }
                return scripted;
            }
            if (!known)
                return Failed(handle, "The mechanical world did not issue this handle.");
            physical.CleanupRequested = true;
            if (!physical.Present)
            {
                if (physical.ContributionActive)
                {
                    physical.LastCleanup = BeadCleanupStatus.Failed;
                    return Failed(physical.Handle, "The attachment is absent and its residual contribution cannot be removed.");
                }
                physical.LastCleanup = BeadCleanupStatus.Cleaned;
                return Receipt(physical.Handle, BeadCleanupStatus.Cleaned, "Already destroyed.");
            }
            physical.ContributionActive = false;
            if (CleanupImmediately)
            {
                physical.Present = false;
                physical.LastCleanup = BeadCleanupStatus.Cleaned;
                return Receipt(physical.Handle, BeadCleanupStatus.Cleaned, "Mechanical immediate destruction.");
            }
            physical.LastCleanup = BeadCleanupStatus.Pending;
            return Receipt(physical.Handle, BeadCleanupStatus.Pending, "Logical removal executed; destruction not confirmed.");
        }

        public BeadCleanupReceipt ObserveCleanup(BeadAttachmentHandle handle)
        {
            ObserveCleanupRequests.Add(handle);
            if (ObserveCleanupScripts.Count != 0)
                return ObserveCleanupScripts.Dequeue()(handle);
            Physical physical;
            if (handle == null || handle.Token == null || !_physical.TryGetValue(handle.Token, out physical))
                return Failed(handle, "The mechanical world never issued this handle.");
            if (!physical.CleanupRequested)
                return Failed(physical.Handle, "No cleanup was requested.");
            if (!physical.Present)
                return Receipt(physical.Handle, BeadCleanupStatus.Cleaned, "Physical absence observed.");
            if (physical.LastCleanup == BeadCleanupStatus.Failed)
                return Failed(physical.Handle, "The previous cleanup attempt failed.");
            if (physical.LastCleanup == BeadCleanupStatus.Pending)
                return Receipt(physical.Handle, BeadCleanupStatus.Pending, "Still physically pending.");
            return Failed(physical.Handle, "A live contribution remains.");
        }

        public BeadPhysicalObservation ObserveAttachment(BeadAttachmentHandle handle)
        {
            ObserveAttachmentTokens.Add(handle == null ? null : handle.Token);
            Physical physical;
            if (handle == null || handle.Token == null || !_physical.TryGetValue(handle.Token, out physical))
                return new BeadPhysicalObservation { Present = false, ContributionActive = false, Message = "Not a known physical attachment." };
            if (!physical.Present)
                return new BeadPhysicalObservation
                {
                    Present = false,
                    ContributionActive = physical.ContributionActive,
                    Message = physical.ContributionActive ? "Object absent; native contribution still active." : "Not physically present."
                };
            return new BeadPhysicalObservation
            {
                Present = true,
                ContributionActive = physical.ContributionActive,
                Message = "Observed physical record."
            };
        }

        public IList<BeadWorldCallback> DrainCallbacks()
        {
            var drained = new List<BeadWorldCallback>(_callbacks);
            _callbacks.Clear();
            return drained;
        }

        public IList<BeadNativeCallFact> DrainNativeCallFacts()
        {
            var drained = new List<BeadNativeCallFact>(_nativeFacts);
            _nativeFacts.Clear();
            return drained;
        }

        private Target FindTarget(string canonicalId, string token)
        {
            foreach (Target target in _targets.Values)
            {
                if (ReferenceEquals(target, null))
                    continue;
                if (target.Status == BeadTargetStatus.Bead && target.CanonicalId == canonicalId && target.InstanceToken == token)
                    return target;
            }
            return null;
        }

        private Target FindCanonical(string canonicalId)
        {
            foreach (Target target in _targets.Values)
            {
                if (target.Status == BeadTargetStatus.Bead && target.CanonicalId == canonicalId)
                    return target;
            }
            throw new KeyNotFoundException("No scripted bead observation for " + canonicalId);
        }

        private static BeadCleanupReceipt Receipt(BeadAttachmentHandle handle, BeadCleanupStatus status, string message)
        {
            return new BeadCleanupReceipt
            {
                DeclarationId = handle.DeclarationId,
                Generation = handle.Generation,
                Token = handle.Token,
                Status = status,
                Message = message
            };
        }

        private static BeadCleanupReceipt Failed(BeadAttachmentHandle handle, string message)
        {
            return new BeadCleanupReceipt
            {
                DeclarationId = handle == null ? null : handle.DeclarationId,
                Generation = handle == null ? 0 : handle.Generation,
                Token = handle == null ? null : handle.Token,
                Status = BeadCleanupStatus.Failed,
                Message = message
            };
        }
    }
}
