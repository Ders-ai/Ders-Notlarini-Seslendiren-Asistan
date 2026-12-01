namespace DersAsistani.Entities.Enums;

public enum DocumentFileType { Pdf = 1, Docx = 2 }

/// <summary>Belgenin yapay zeka işleme hattındaki durumu.</summary>
public enum DocumentStatus { Uploaded = 1, Processing = 2, Ready = 3, Failed = 4 }

public enum AudioKind { FullText = 1, Section = 2, Summary = 3, Flashcard = 4 }

public enum ProcessingStatus { Pending = 1, Processing = 2, Ready = 3, Failed = 4 }

public enum SummaryLength { Short = 1, Medium = 2, Long = 3 }

/// <summary>Paylaşılabilir içeriklerin gizlilik düzeyi (İşbirlikçi Ağ modülü).</summary>
public enum Visibility { Private = 1, Friends = 2, Public = 3 }

public enum FriendshipStatus { Pending = 1, Accepted = 2, Rejected = 3, Blocked = 4 }
