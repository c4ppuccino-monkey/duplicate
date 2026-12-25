export interface ArchiveMatch {
  id: string;
  originalName: string;
  fullLocation: string;
}

export interface DocumentRow extends ArchiveMatch {
  sha256: string;
  sizeBytes: string;
  createdUtc: string;
}

export interface Conflict {
  code: 'duplicate_document';
  sha256: string;
  matches: ArchiveMatch[];
}

export interface Selection {
  localRoots: string[];
  compare: boolean;
  recursive: boolean;
  reference?: { sizeBytes: string; sha256: string };
  includeArchive: boolean;
  buckets: { bucket: string; prefix: string }[];
}

export interface Group {
  sha256: string;
  sizeBytes: string;
  copyCount: number;
  totalGroupBytes: string;
  redundantBytes: string;
  copies: { source: string; name: string; fullLocation: string; bucket?: string; key?: string }[];
}

export interface Snapshot {
  inventoryBytes: string;
  avoidedBytes: string;
  matchingMilliseconds: number;
  status: 'complete' | 'partial';
  locations: { source: string; location: string; direct: number; total: number }[];
  summary: {
    groupCount: number; matchingLocations: number; redundantCopies: number;
    redundantBytes: string; totalGroupBytes: string; freshHashes: number;
    reusedHashes: number; inventoryCount: number; skippedUniqueSize: number; bytesStreamed: string;
  };
  warnings: { source: string; location: string; code: string; message: string }[];
  groups: Group[];
}

export const headers = { 'X-Duplicate-Finder': '1' };
