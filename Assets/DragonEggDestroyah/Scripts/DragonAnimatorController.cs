using System.Collections;
using UnityEngine;

[RequireComponent(typeof(Animator))]
public class DragonAnimatorController : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private Animator animator;

    [Header("Layer Names")]
    [SerializeField] private string wingLayerName = "WingControl";
    [SerializeField] private string tailLayerName = "TailControl";
    [SerializeField] private string headLayerName = "HeadAction";

    [Header("Overlay Timing")]
    [SerializeField] private float layerFadeIn = 0.08f;
    [SerializeField] private float overlayHoldTime = 0.72f;
    [SerializeField] private float layerFadeOut = 0.16f;

    private int wingLayer = -1;
    private int tailLayer = -1;
    private int headLayer = -1;

    private Coroutine wingRoutine;
    private Coroutine tailRoutine;
    private Coroutine headRoutine;

    private void Reset()
    {
        animator = GetComponent<Animator>();
    }

    private void Awake()
    {
        if (animator == null)
            animator = GetComponent<Animator>();

        if (animator == null)
        {
            Debug.LogError("DragonAnimatorController needs an Animator on the same dragon root.", this);
            enabled = false;
            return;
        }

        animator.applyRootMotion = false;
        wingLayer = animator.GetLayerIndex(wingLayerName);
        tailLayer = animator.GetLayerIndex(tailLayerName);
        headLayer = animator.GetLayerIndex(headLayerName);

        SetLayerToZero(wingLayer);
        SetLayerToZero(tailLayer);
        SetLayerToZero(headLayer);
    }

    private void Start()
    {
        CheckParameter("Grounded", AnimatorControllerParameterType.Bool);
        CheckParameter("MoveSpeed", AnimatorControllerParameterType.Float);
        CheckParameter("FlightMode", AnimatorControllerParameterType.Int);
        CheckParameter("Takeoff", AnimatorControllerParameterType.Trigger);
        CheckParameter("Land", AnimatorControllerParameterType.Trigger);
        CheckParameter("PowerStroke", AnimatorControllerParameterType.Trigger);
        CheckParameter("GroundFireAttack", AnimatorControllerParameterType.Trigger);
        CheckParameter("BankLeft", AnimatorControllerParameterType.Trigger);
        CheckParameter("BankRight", AnimatorControllerParameterType.Trigger);
        CheckParameter("TailPitchUp", AnimatorControllerParameterType.Trigger);
        CheckParameter("TailPitchDown", AnimatorControllerParameterType.Trigger);
        CheckParameter("TailYawLeft", AnimatorControllerParameterType.Trigger);
        CheckParameter("TailYawRight", AnimatorControllerParameterType.Trigger);
        CheckParameter("HeadFirePose", AnimatorControllerParameterType.Trigger);

        CheckLayer(wingLayer, wingLayerName);
        CheckLayer(tailLayer, tailLayerName);
        CheckLayer(headLayer, headLayerName);
    }

    public void SetGrounded(bool value)
    {
        SetBool("Grounded", value);
    }

    public void SetMoveSpeed(float speed)
    {
        if (HasParameter("MoveSpeed", AnimatorControllerParameterType.Float))
            animator.SetFloat("MoveSpeed", speed, 0.12f, Time.deltaTime);
    }

    public void SetFlightMode(int mode)
    {
        if (HasParameter("FlightMode", AnimatorControllerParameterType.Int))
            animator.SetInteger("FlightMode", mode);
    }

    public void PlayTakeoff() { SetTrigger("Takeoff"); }
    public void PlayLanding() { SetTrigger("Land"); }
    public void PlayPowerStroke() { SetTrigger("PowerStroke"); }
    public void PlayGroundFire() { SetTrigger("GroundFireAttack"); }
    public void PlayHeadFirePose() { PlayOverlay(headLayer, "HeadFirePose", ref headRoutine); }

    public void PlayBankLeft() { PlayOverlay(wingLayer, "BankLeft", ref wingRoutine); }
    public void PlayBankRight() { PlayOverlay(wingLayer, "BankRight", ref wingRoutine); }

    public void PlayTailPitchUp() { PlayOverlay(tailLayer, "TailPitchUp", ref tailRoutine); }
    public void PlayTailPitchDown() { PlayOverlay(tailLayer, "TailPitchDown", ref tailRoutine); }
    public void PlayTailYawLeft() { PlayOverlay(tailLayer, "TailYawLeft", ref tailRoutine); }
    public void PlayTailYawRight() { PlayOverlay(tailLayer, "TailYawRight", ref tailRoutine); }

    private void PlayOverlay(int layer, string trigger, ref Coroutine runningRoutine)
    {
        if (layer < 0 || !HasParameter(trigger, AnimatorControllerParameterType.Trigger))
            return;

        animator.ResetTrigger(trigger);
        animator.SetTrigger(trigger);

        if (runningRoutine != null)
            StopCoroutine(runningRoutine);

        runningRoutine = StartCoroutine(FadeOverlay(layer));
    }

    private IEnumerator FadeOverlay(int layer)
    {
        yield return FadeLayer(layer, 1f, layerFadeIn);
        yield return new WaitForSeconds(overlayHoldTime);
        yield return FadeLayer(layer, 0f, layerFadeOut);
    }

    private IEnumerator FadeLayer(int layer, float target, float duration)
    {
        if (duration <= 0f)
        {
            animator.SetLayerWeight(layer, target);
            yield break;
        }

        float start = animator.GetLayerWeight(layer);
        float timer = 0f;

        while (timer < duration)
        {
            timer += Time.deltaTime;
            animator.SetLayerWeight(layer, Mathf.Lerp(start, target, timer / duration));
            yield return null;
        }

        animator.SetLayerWeight(layer, target);
    }

    private void SetLayerToZero(int layer)
    {
        if (layer >= 0)
            animator.SetLayerWeight(layer, 0f);
    }

    private void SetBool(string parameter, bool value)
    {
        if (HasParameter(parameter, AnimatorControllerParameterType.Bool))
            animator.SetBool(parameter, value);
    }

    private void SetTrigger(string parameter)
    {
        if (HasParameter(parameter, AnimatorControllerParameterType.Trigger))
            animator.SetTrigger(parameter);
    }

    private bool HasParameter(string parameter, AnimatorControllerParameterType type)
    {
        foreach (AnimatorControllerParameter item in animator.parameters)
        {
            if (item.name == parameter && item.type == type)
                return true;
        }

        return false;
    }

    private void CheckParameter(string parameter, AnimatorControllerParameterType type)
    {
        if (!HasParameter(parameter, type))
            Debug.LogWarning("Dragon Animator is missing parameter '" + parameter + "' (" + type + ").", this);
    }

    private void CheckLayer(int index, string layerName)
    {
        if (index < 0)
            Debug.LogWarning("Dragon Animator is missing layer '" + layerName + "'. Check the layer name.", this);
    }
}
