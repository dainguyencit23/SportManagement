namespace SportManagement.Services.Implements
{
    public class RecoverySettings
    {
        public const string SectionName = "Recovery";
        // Số phương án tối đa lưu cho mỗi booking bị ảnh hưởng
        public int MaxOptions { get; set; } = 3;
        // Trọng số chấm điểm (Fig 5: cùng trung tâm 40%, giá 30%, chất lượng 30%)
        public double SameCenterWeight { get; set; } = 40;
        public double PriceWeight { get; set; } = 30;
        public double QualityWeight { get; set; } = 30;
        // Điểm chất lượng (0..1) cho trung tâm chưa có review
        public double DefaultQualityScore { get; set; } = 0.5;
        // ExpiresAt = giờ bắt đầu booking - số phút này. 0 = đúng giờ bắt đầu (theo tài liệu)
        public int ExpireBeforeStartMinutes { get; set; } = 0;
        // Chu kỳ chạy job hết hạn (Fig 28)
        public int JobIntervalSeconds { get; set; } = 60;

        // Recovery đang ở AwaitingUserConfirmation (đang thu tiền / đổi sân) quá hạn + số phút này
        // thì coi là treo và job hết hạn sẽ xử lý.
        public int StaleClaimMinutes { get; set; } = 15;

        // Thử lại hoàn tiền cho booking đã bị recovery hủy: chạy mỗi N phút, chỉ xét recovery đóng trong N giờ gần nhất
        public int RefundRetryIntervalMinutes { get; set; } = 10;
        public int RefundRetryWindowHours { get; set; } = 72;
    }
}
