using UnityEngine;
using System.Collections.Generic;

public static class DNAMutator
{
    /// <summary>
    /// Deep copies the parent DNA and applies parametric mutations across all evolutionary traits.
    /// Structural mutations (adding/removing limbs or brain nodes) can be integrated here later.
    /// </summary>
    /// <param name="parent">The DNA of the surviving parent</param>
    /// <param name="rate">0.0 to 1.0 chance for each gene to mutate</param>
    /// <param name="impact">Severity multiplier for the mutation delta</param>
    /// <returns>A unique, mutated child DNA</returns>
    public static AnimalDNA Mutate(AnimalDNA parent, float rate, float impact)
    {
        AnimalDNA child = parent.Clone();

        // 1. Mutate Body Plan
        child.BodyPlan.PosturePitch = MutateFloat(child.BodyPlan.PosturePitch, rate, 15f * impact, -45f, 90f);
        child.BodyPlan.SpineStiffness = MutateFloat(child.BodyPlan.SpineStiffness, rate, 0.2f * impact, 0f, 1f);
        child.BodyPlan.SpineSegmentLength = MutateFloat(child.BodyPlan.SpineSegmentLength, rate, 0.02f * impact, 0.02f, 0.4f);
        child.BodyPlan.TailSegmentLength = MutateFloat(child.BodyPlan.TailSegmentLength, rate, 0.02f * impact, 0.02f, 0.4f);
        
        if (child.BodyPlan.Limbs != null)
        {
            for (int i = 0; i < child.BodyPlan.Limbs.Count; i++)
            {
                child.BodyPlan.Limbs[i] = MutateLimb(child.BodyPlan.Limbs[i], rate, impact);
            }
        }

        // 2. Mutate Morphogenesis
        child.Morphogenesis.GlobalGrowthRate = MutateFloat(child.Morphogenesis.GlobalGrowthRate, rate, 0.2f * impact, 0.5f, 2.0f);
        if (child.Morphogenesis.Regions != null)
        {
            for (int i = 0; i < child.Morphogenesis.Regions.Count; i++)
            {
                var region = child.Morphogenesis.Regions[i];
                region.RelativeSize = MutateFloat(region.RelativeSize, rate, 0.3f * impact, 0.5f, 3.0f);
                child.Morphogenesis.Regions[i] = region;
            }
        }

        // 3. Mutate Tissue
        child.Tissue.MuscleMass = MutateFloat(child.Tissue.MuscleMass, rate, 1.0f * impact, 0f, 10f);
        child.Tissue.FatMass = MutateFloat(child.Tissue.FatMass, rate, 1.0f * impact, 0f, 10f);
        child.Tissue.ArmorMass = MutateFloat(child.Tissue.ArmorMass, rate, 1.0f * impact, 0f, 10f);

        // 4. Mutate Features & Membranes
        child.Features.Density = MutateFloat(child.Features.Density, rate, 0.2f * impact, 0f, 2f);
        child.Features.Length = MutateFloat(child.Features.Length, rate, 0.2f * impact, 0f, 2f);
        child.Features.Thickness = MutateFloat(child.Features.Thickness, rate, 0.1f * impact, 0f, 1f);
        child.Membranes.WebbingAmount = MutateFloat(child.Membranes.WebbingAmount, rate, 0.2f * impact, 0f, 1f);

        // 5. Mutate Organs
        if (child.Organs != null)
        {
            for (int i = 0; i < child.Organs.Count; i++)
            {
                var organ = child.Organs[i];
                organ.SurfaceAngleAround = MutateFloat(organ.SurfaceAngleAround, rate, 15f * impact, -180f, 180f);
                organ.MorphWidth = MutateFloat(organ.MorphWidth, rate, 0.3f * impact, 0.2f, 3f);
                organ.MorphLength = MutateFloat(organ.MorphLength, rate, 0.3f * impact, 0.2f, 3f);
                organ.MorphSharpness = MutateFloat(organ.MorphSharpness, rate, 0.3f * impact, 0f, 3f);
                child.Organs[i] = organ;
            }
        }

        // 6. Mutate Skin
        child.Skin.PrimaryColor = MutateColor(child.Skin.PrimaryColor, rate, 0.15f * impact);
        child.Skin.SecondaryColor = MutateColor(child.Skin.SecondaryColor, rate, 0.15f * impact);

        // 7. Mutate Brain (Weights)
        if (child.Brain.Synapses != null)
        {
            for (int i = 0; i < child.Brain.Synapses.Count; i++)
            {
                var syn = child.Brain.Synapses[i];
                // Brain mutations are highly sensitive, so impact is slightly damped here
                syn.Weight = MutateFloat(syn.Weight, rate, 0.5f * impact, -5f, 5f);
                child.Brain.Synapses[i] = syn;
            }
        }

        return child;
    }

    private static LimbDNA MutateLimb(LimbDNA limb, float rate, float impact)
    {
        limb.Pitch = MutateFloat(limb.Pitch, rate, 15f * impact, -180f, 180f);
        limb.Yaw = MutateFloat(limb.Yaw, rate, 15f * impact, -180f, 180f);
        limb.Roll = MutateFloat(limb.Roll, rate, 15f * impact, -180f, 180f);
        limb.AttachmentSpacing = MutateFloat(limb.AttachmentSpacing, rate, 0.02f * impact, 0f, 0.2f);

        if (limb.BoneLengths != null)
        {
            for (int i = 0; i < limb.BoneLengths.Length; i++)
            {
                limb.BoneLengths[i] = MutateFloat(limb.BoneLengths[i], rate, 0.02f * impact, 0.01f, 0.4f);
            }
        }

        if (limb.ChildLimbs != null)
        {
            for (int i = 0; i < limb.ChildLimbs.Count; i++)
            {
                limb.ChildLimbs[i] = MutateLimb(limb.ChildLimbs[i], rate, impact);
            }
        }

        return limb;
    }

    // --- Core Math Helpers ---

    private static float MutateFloat(float currentValue, float rate, float impact, float min, float max)
    {
        if (Random.value > rate) return currentValue;
        
        float delta = Random.Range(-impact, impact);
        return Mathf.Clamp(currentValue + delta, min, max);
    }

    private static int MutateInt(int currentValue, float rate, int impact, int min, int max)
    {
        if (Random.value > rate) return currentValue;
        
        int delta = Random.Range(-impact, impact + 1);
        return Mathf.Clamp(currentValue + delta, min, max);
    }

    private static Color MutateColor(Color current, float rate, float impact)
    {
        if (Random.value > rate) return current;

        // Shift in HSV space to keep mutations looking biological (shifting hue rather than turning grey)
        Color.RGBToHSV(current, out float h, out float s, out float v);
        
        h = Mathf.Repeat(h + Random.Range(-impact, impact), 1f);
        s = Mathf.Clamp01(s + Random.Range(-impact, impact));
        v = Mathf.Clamp01(v + Random.Range(-impact, impact));
        
        Color newColor = Color.HSVToRGB(h, s, v);
        newColor.a = current.a; // Preserve explicit alpha states (used as fallbacks in some of your systems)
        return newColor;
    }
}
