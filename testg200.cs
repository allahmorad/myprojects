public class OvertimeCalculator
{
    public List<OvertimeSegmentDto> ApplyPolicyAndDistributePermit(
        List<OvertimeSegmentDto> segments, 
        OvertimePolicyDto policy)
    {
        // ابتدا سگمنت‌ها را بر اساس نوع گروه‌بندی می‌کنیم
        var beforeSegments = segments.Where(s => s.Type == OvertimeType.Before).ToList();
        var betweenSegments = segments.Where(s => s.Type == OvertimeType.Between).ToList();
        var afterSegments = segments.Where(s => s.Type == OvertimeType.After).ToList();

        // محاسبه کل اضافه کار بدون مجوز برای هر نوع
        var totalBefore = beforeSegments.Sum(s => s.OvertimeWithoutPermit);
        var totalBetween = betweenSegments.Sum(s => s.OvertimeWithoutPermit);
        var totalAfter = afterSegments.Sum(s => s.OvertimeWithoutPermit);

        // محاسبه مقادیر M1, M2, M3
        var m1 = CalculateM1(policy, totalBefore);
        var m2 = CalculateM2(policy, totalBetween);
        var m3 = CalculateM3(policy, totalAfter);

        // محاسبه مقادیر t1, t2, t3 (اضافه کار با مجوز برای هر نوع)
        var t1 = TimeSpan.FromMinutes(Math.Min(m1.TotalMinutes, totalBefore.TotalMinutes));
        var t2 = TimeSpan.FromMinutes(Math.Min(m2.TotalMinutes, totalBetween.TotalMinutes));
        var t3 = TimeSpan.FromMinutes(Math.Min(m3.TotalMinutes, totalAfter.TotalMinutes));

        // اعمال حداقل‌های اضافه کار
        t1 = ApplyMinimumThreshold(t1, policy.MinOvertimeBefore, totalBefore);
        t2 = ApplyMinimumThreshold(t2, policy.MinOvertimeBetween, totalBetween);
        t3 = ApplyMinimumThreshold(t3, policy.MinOvertimeAfter, totalAfter);

        // توزیع مجوزها بین سگمنت‌ها
        DistributePermits(beforeSegments, t1);
        DistributePermits(betweenSegments, t2);
        DistributePermits(afterSegments, t3);

        // ترکیب مجدد سگمنت‌ها
        var result = new List<OvertimeSegmentDto>();
        result.AddRange(beforeSegments);
        result.AddRange(betweenSegments);
        result.AddRange(afterSegments);

        return result;
    }

    private TimeSpan CalculateM1(OvertimePolicyDto policy, TimeSpan totalBefore)
    {
        var values = new List<TimeSpan?>
        {
            policy.MaxAllowedOvertimePerDay,
            policy.ShiftMaxOverTimePerDay,
            policy.OvertimeTotal,
            policy.OvertimeWithoutApprovalBefore,
            policy.MaxOvertimeBefore,
            policy.OvertimeBefore
        };

        return CalculateMin(values);
    }

    private TimeSpan CalculateM2(OvertimePolicyDto policy, TimeSpan totalBetween)
    {
        var values = new List<TimeSpan?>
        {
            policy.MaxAllowedOvertimePerDay,
            policy.ShiftMaxOverTimePerDay,
            policy.OvertimeTotal,
            policy.OvertimeWithoutApprovalBetween,
            policy.MaxOvertimeBetween,
            policy.OvertimeBetween
        };

        return CalculateMin(values);
    }

    private TimeSpan CalculateM3(OvertimePolicyDto policy, TimeSpan totalAfter)
    {
        var values = new List<TimeSpan?>
        {
            policy.MaxAllowedOvertimePerDay,
            policy.ShiftMaxOverTimePerDay,
            policy.OvertimeTotal,
            policy.OvertimeWithoutApprovalAfter,
            policy.MaxOvertimeAfter,
            policy.OvertimeAfter
        };

        return CalculateMin(values);
    }

    private TimeSpan CalculateMin(List<TimeSpan?> values)
    {
        TimeSpan? min = null;
        foreach (var value in values)
        {
            if (value.HasValue)
            {
                if (!min.HasValue || value.Value < min.Value)
                {
                    min = value;
                }
            }
        }

        return min ?? TimeSpan.Zero;
    }

    private TimeSpan ApplyMinimumThreshold(TimeSpan permitted, TimeSpan minThreshold, TimeSpan total)
    {
        // اگر کل اضافه کار کمتر از حداقل باشد، هیچ مجوزی تعلق نمی‌گیرد
        if (total < minThreshold)
        {
            return TimeSpan.Zero;
        }
        
        // اگر اضافه کار با مجوز کمتر از حداقل باشد، باید بررسی شود
        if (permitted > TimeSpan.Zero && permitted < minThreshold)
        {
            // اگر کل اضافه کار بیشتر از حداقل است، اما مجوز کمتر است
            // در این صورت یا کل را با مجوز حساب می‌کنیم یا هیچ کدام را
            return total >= minThreshold ? permitted : TimeSpan.Zero;
        }

        return permitted;
    }

    private void DistributePermits(List<OvertimeSegmentDto> segments, TimeSpan totalPermit)
    {
        var remainingPermit = totalPermit;

        foreach (var segment in segments)
        {
            if (remainingPermit <= TimeSpan.Zero)
            {
                // همه مجوزها توزیع شده‌اند
                segment.OvertimeWithPermit = TimeSpan.Zero;
                segment.OvertimeWithoutPermit = segment.OvertimeWithoutPermit; // بدون تغییر
                continue;
            }

            if (segment.OvertimeWithoutPermit <= remainingPermit)
            {
                // کل این سگمنت می‌تواند با مجوز باشد
                segment.OvertimeWithPermit = segment.OvertimeWithoutPermit;
                segment.OvertimeWithoutPermit = TimeSpan.Zero;
                remainingPermit -= segment.OvertimeWithPermit;
            }
            else
            {
                // فقط بخشی از این سگمنت می‌تواند با مجوز باشد
                segment.OvertimeWithPermit = remainingPermit;
                segment.OvertimeWithoutPermit = segment.OvertimeWithoutPermit - remainingPermit;
                remainingPermit = TimeSpan.Zero;
            }
        }
    }
}