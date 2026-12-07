// A shader with a known compile error, for live:shader_errors (tools/live_acceptance.py). The run imports it into the
// acceptance project's Content/Acceptance folder and loads it. The compiler reports X3004 for undefined_value.
#include "./Flax/Common.hlsl"

META_PS(true, FEATURE_LEVEL_ES2)
float4 PS_Broken() : SV_Target
{
    return undefined_value;
}
