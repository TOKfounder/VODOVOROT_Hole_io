using UnityEngine;
using System.Collections;
using System.Collections.Generic;

public class FallingObject : MonoBehaviour
{
	public int value;
	public Vector3 size;
	public float V3;
	public Renderer rend;
	public bool isTriggered = false;
	public bool isColon = false;

	private Vector3 startPosition;
	private Quaternion startRotation;
	private Rigidbody rb;
	private Collider col;
	private Collider[] objectColliders;
	private Coroutine myCoroutine;
	private Vodovorot.Stage2.CascadeProp cascadeProp;
	private bool spawnStatsReady;
	private List<HoleParent> candidateHoles;
	private bool selectionQueued;

	private const float SwitchImprovementFactorSqr = 0.8464f; // 0.92 * 0.92 => новая дыра ближе хотя бы на 8%

	public HoleParent CurrentHole { get; set; }

	void Awake()
	{
		col = GetComponent<Collider>();
		if (col == null)
		{
			col = gameObject.AddComponent<BoxCollider>();
		}
		rb = GetComponent<Rigidbody>();
		if (rb == null)
		{
			rb = gameObject.AddComponent<Rigidbody>();
		}
		rb.isKinematic = true;
		rend = GetComponent<Renderer>();
		if (rend == null)
		{
			Destroy(GetComponent<FallingObject>());
		}

		CacheObjectColliders();
}

	void Start()
	{
		gameObject.layer = 7;
		IgnoreAllRegisteredPlatforms();
		RefreshSpawnStats();
		spawnStatsReady = true;
		VodovorotGameManager.Instance.GamingManager.AllValues += value;
	}

	internal bool AdvanceFallSelection()
	{
		if (!isActiveAndEnabled || !rb.isKinematic)
			return false;

		CleanupCandidateHoles();
		EvaluateBestHole();
		return rb.isKinematic && candidateHoles?.Count > 0;
	}

	internal void ReleaseFallSelection() => selectionQueued = false;

	private void OnDisable() => candidateHoles?.Clear();

	IEnumerator DelayForUpdateCurrentHole()
	{
		yield return new WaitForSeconds(4f);
		if (!rb.isKinematic)
			ResetToStart();
	}

	private void OnTriggerEnter(Collider other)
	{
		RegisterCandidateHole(other);
	}

	private void OnTriggerStay(Collider other)
	{
		RegisterCandidateHole(other);
	}

	private void OnTriggerExit(Collider other)
	{
		if (!other.CompareTag("Player"))
			return;

		HoleParent hole = other.GetComponentInParent<HoleParent>();
		if (hole == null)
			return;

		candidateHoles?.Remove(hole);
	}

	public void PrepareForSpawn(bool colon)
	{
		isColon = colon;
		ResetRuntimeState();
		RefreshSpawnStats();
		SetCurrentHole(null);
	}

	private Vector3 GetVisualSize()
	{
		Bounds totalBounds = new Bounds(transform.position, Vector3.zero);
		Collider collider = GetComponent<Collider>();
		if (collider != null && collider.enabled)
		{
			totalBounds.Encapsulate(collider.bounds);
			return totalBounds.size;
		}
		Renderer renderer = GetComponent<Renderer>();
		if (renderer != null && renderer.enabled)
		{
			totalBounds.Encapsulate(renderer.bounds);
		}
		return totalBounds.size;
	}

	private void ResetRuntimeState()
	{
		rb.isKinematic = true;
		rb.useGravity = true;
		rb.detectCollisions = true;
		rb.linearVelocity = Vector3.zero;
		rb.angularVelocity = Vector3.zero;
		isTriggered = false;
		col.enabled = true;
		rend.enabled = true;
		candidateHoles?.Clear();

		if (myCoroutine != null)
		{
			StopCoroutine(myCoroutine);
			myCoroutine = null;
		}
	}

	private void RefreshSpawnStats()
	{
		size = GetVisualSize();
		V3 = size.x * size.y * size.z;
		startPosition = transform.position;
		startRotation = transform.rotation;

		if (V3 <= 0.087f)
		{
			value = 1;
		}
		else if (V3 <= 0.51f)
		{
			value = 2;
		}
		else if (V3 <= 10.63f)
		{
			value = 3;
		}
		else if (V3 <= 20f)
		{
			value = 5;
		}
		else if (V3 <= 60f)
		{
			value = 10;
		}
		else if (V3 <= 100f)
		{
			value = 25;
		}
		else if (V3 <= 250f)
		{
			value = 40;
		}
		else if (V3 <= 860f)
		{
			value = 60;
		}
		else
		{
			value = 100;
		}

		rb.mass = V3 * 50;
		rb.linearDamping = 4;
		rb.angularDamping = 4;
	}


	public void ResetToStart()
	{
		transform.position = cascadeProp != null ? cascadeProp.SafeResetPosition(startPosition) : startPosition;
		transform.rotation = startRotation;
		rb.isKinematic = true;
		isTriggered = false;
		col.enabled = true;
		rend.enabled = true;
		candidateHoles?.Clear();
		if (myCoroutine != null) StopCoroutine(myCoroutine);

		SetCurrentHole(null);
	}

	public void OnScored(HoleParent hole)
	{
		if (hole == null || value <= 0) return;
		int scoredValue = value;
		hole.AddScore(scoredValue);
		Vodovorot.Stage2.Stage2Audio.PlayAbsorption(hole, scoredValue, size);
		value = 0;
		VodovorotGameManager.Instance?.GamingManager?.RegisterPlayerAbsorption(hole, scoredValue, this);

		rb.isKinematic = true;
		col.enabled = false;
		rend.enabled = false;
		candidateHoles?.Clear();
		SetCurrentHole(null);

		if (myCoroutine != null) StopCoroutine(myCoroutine);

		// Если это колón и его съел игрок — спавним Helper
		if (isColon && hole is BlackHoleController playerHole)
		{
			playerHole.OnColonAbsorbed(transform);
		}
	}

	private void RegisterCandidateHole(Collider other)
	{
		if (!isActiveAndEnabled || !other.CompareTag("Player"))
			return;

		HoleParent hole = other.GetComponentInParent<HoleParent>();
		if (hole == null)
			return;

		if (hole.holeType == HoleParent.TypeOfHole.player && !CanBeEatenBy(hole))
			hole.ReportRejectedTarget(this);
		candidateHoles ??= new List<HoleParent>(4);
		if (!candidateHoles.Contains(hole))
			candidateHoles.Add(hole);
		if (!selectionQueued && rb.isKinematic)
		{
			GamingManager round = VodovorotGameManager.Instance?.GamingManager;
			if (round == null) return;
			selectionQueued = true;
			round.ScheduleFallSelection(this);
		}
	}

	private void CacheObjectColliders()
	{
		objectColliders = GetComponentsInChildren<Collider>(true);
	}

	private void IgnoreAllRegisteredPlatforms()
	{
		foreach (var plat in VodovorotGameManager.allPlatforms)
		{
			SetCollisionWithCollider(plat, true);
		}

		for (int i = 0; i < HoleParent.holeList.Count; i++)
		{
			SetHolePlatformCollisions(HoleParent.holeList[i], true);
		}
	}

	private void SetHolePlatformCollisions(HoleParent hole, bool ignore)
	{
		if (hole == null)
			return;

		Collider[] holeColliders = hole.CollisionParts;
		for (int i = 0; i < holeColliders.Length; i++)
		{
			Collider holeCollider = holeColliders[i];
			if (holeCollider == null || holeCollider.isTrigger)
				continue;

			SetCollisionWithCollider(holeCollider, ignore);
		}
	}

	private void SetCollisionWithCollider(Collider targetCollider, bool ignore)
	{
		if (targetCollider == null || objectColliders == null)
			return;

		for (int i = 0; i < objectColliders.Length; i++)
		{
			Collider objectCollider = objectColliders[i];
			if (objectCollider == null || objectCollider == targetCollider)
				continue;

			Physics.IgnoreCollision(targetCollider, objectCollider, ignore);
		}
	}

	private void CleanupCandidateHoles()
	{
		if (candidateHoles == null) return;
		for (int i = candidateHoles.Count - 1; i >= 0; i--)
		{
			if (candidateHoles[i] == null)
				candidateHoles.RemoveAt(i);
		}
	}

	private void EvaluateBestHole()
	{
		HoleParent bestHole = null;
		float bestDistanceSqr = float.PositiveInfinity;
		int bestPriority = int.MaxValue;

		int count = candidateHoles?.Count ?? 0;
		for (int i = 0; i < count; i++)
		{
			HoleParent hole = candidateHoles[i];
			if (!CanBeEatenBy(hole))
				continue;

			int holePriority = GetHolePriority(hole);
			float distanceSqr = GetDistanceToHoleCenterSqr(hole);
			if (holePriority < bestPriority || (holePriority == bestPriority && distanceSqr < bestDistanceSqr))
			{
				bestPriority = holePriority;
				bestDistanceSqr = distanceSqr;
				bestHole = hole;
			}
		}

		if (bestHole == null)
		{
			if (!isTriggered)
				SetCurrentHole(null);
			return;
		}

		if (ShouldSwitchTo(bestHole, bestDistanceSqr))
			SetCurrentHole(bestHole);

		TryActivateCurrentHole();
	}

	private bool ShouldSwitchTo(HoleParent bestHole, float bestDistanceSqr)
	{
		if (bestHole == CurrentHole)
			return false;

		if (CurrentHole == null)
			return true;

		if (!candidateHoles.Contains(CurrentHole))
			return true;

		if (!CanBeEatenBy(CurrentHole))
			return true;

		int bestPriority = GetHolePriority(bestHole);
		int currentPriority = GetHolePriority(CurrentHole);
		if (bestPriority < currentPriority)
			return true;
		if (bestPriority > currentPriority)
			return false;

		float currentDistanceSqr = GetDistanceToHoleCenterSqr(CurrentHole);
		return bestDistanceSqr <= currentDistanceSqr * SwitchImprovementFactorSqr;
	}

	private int GetHolePriority(HoleParent hole)
	{
		if (hole == null)
			return int.MaxValue;

		return hole.holeType == HoleParent.TypeOfHole.player ? 0 : 1;
	}

	private void SetCurrentHole(HoleParent newHole)
	{
		if (CurrentHole == newHole)
			return;

		if (CurrentHole != null)
			CurrentHole.nearbyFallingObjects.Remove(this);

		CurrentHole = newHole;
		UpdatePlatformCollisions();
	}

	private void TryActivateCurrentHole()
	{
		if (CurrentHole == null || isTriggered || !rb.isKinematic)
			return;

		isTriggered = true;
		rb.isKinematic = false;
		cascadeProp?.RememberHole(CurrentHole);

		if (!CurrentHole.nearbyFallingObjects.Contains(this))
			CurrentHole.nearbyFallingObjects.Add(this);

		if (!isColon)
		{
			if (myCoroutine != null) StopCoroutine(myCoroutine);
			myCoroutine = StartCoroutine(DelayForUpdateCurrentHole());
		}
	}

	// Stage 2 only relocates existing City props after their original size/value was cached.
	// It must never call RefreshSpawnStats again or substitute a smaller collider for fit.
	internal bool CanArrangeCascade => spawnStatsReady && value > 0 && !isColon && !isTriggered &&
		rb != null && rb.isKinematic && col != null && col.enabled && !col.isTrigger;
	internal Bounds CascadeBounds => col != null ? col.bounds : new Bounds(transform.position, size);

	internal bool ArrangeCascade(Vector3 position, Vodovorot.Stage2.CascadeProp member)
	{
		if (!CanArrangeCascade) return false;
		cascadeProp = member;
		Vodovorot.Stage2.CascadePhysics.AssignOwnedColliders(this);
		transform.position = position;
		rb.position = position;
		startPosition = position;
		return true;
	}

	internal bool TryBeginCascadeFall(HoleParent hole)
	{
		if (cascadeProp == null || !CanArrangeCascade || hole == null || !hole.isActiveAndEnabled ||
			!CanBeEatenBy(hole)) return false;

		// Only the small support group within reach of the hole that removed its support wakes.
		Bounds bounds = CascadeBounds;
		Vector3 delta = bounds.center - hole.transform.position;
		delta.y = 0f;
		float reach = Mathf.Max(hole.size.x, hole.size.z) * .5f + Mathf.Max(bounds.extents.x, bounds.extents.z);
		if (delta.sqrMagnitude > reach * reach) return false;
		SetCurrentHole(hole);
		TryActivateCurrentHole();
		return isTriggered;
	}

	// The vortex moves an eligible prop toward the real trigger. Only the
	// existing trigger and fall path can claim the object or give it a score.
	internal void ApplyVortex(HoleParent player, Vector3 mouth, float radius, float multiplier)
	{
		Vector3 toward = mouth - rb.position;
		toward.y = 0f;
		if (toward.sqrMagnitude <= .001f || multiplier <= 1f)
			return;

		if (!rb.isKinematic)
		{
			if (CurrentHole != player || !isTriggered)
				return;
			rb.AddForce(toward.normalized * (Physics.gravity.magnitude * (multiplier - 1f)), ForceMode.Acceleration);
			rb.AddForce(Vector3.down * (Physics.gravity.magnitude * (multiplier - 1f)), ForceMode.Acceleration);
			return;
		}

		Bounds bounds = col.bounds;
		Vector3 edge = bounds.ClosestPoint(mouth) - mouth;
		edge.y = 0f;
		if (!IsAvailableTarget || edge.sqrMagnitude > radius * radius)
			return;

		float step = Mathf.Min(toward.magnitude, (multiplier - 1f) * 2.5f * Time.fixedDeltaTime);
		rb.MovePosition(rb.position + toward.normalized * step);
	}

	// Presentation reuses the actual fit rule; a hint never changes physics or value.
	public bool CanBeEatenBy(HoleParent hole)
	{
		if (hole == null)
			return false;

		if (isColon)
			return hole.holeType == HoleParent.TypeOfHole.player;

		return hole.holeType == HoleParent.TypeOfHole.enemy
			? Tool.CanFitForHelperAndEnemies(size, hole.GetFitSize())
			: Tool.CanFit2D(size, hole.GetFitSize());
	}

	public bool IsAvailableTarget => value > 0 && !isTriggered && isActiveAndEnabled &&
		rb != null && rb.isKinematic && col != null && col.enabled && rend != null && rend.enabled;

	private float GetDistanceToHoleCenterSqr(HoleParent hole)
	{
		Vector3 delta = transform.position - GetHoleReferencePoint(hole);
		delta.y = 0f;
		return delta.sqrMagnitude;
	}

	/// <summary>
	/// Обновляет коллизии так, чтобы объект взаимодействовал только с платформой текущей дыры
	/// </summary>
	private void UpdatePlatformCollisions()
	{
		IgnoreAllRegisteredPlatforms();
		SetHolePlatformCollisions(CurrentHole, false);
	}

	private Vector3 GetHoleReferencePoint(HoleParent hole)
	{
		if (hole != null && hole.platform != null)
			return hole.platform.bounds.center;

		return hole != null ? hole.transform.position : transform.position;
	}
}
