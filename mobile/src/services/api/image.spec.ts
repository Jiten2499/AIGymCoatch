import { describe, expect, it } from '@jest/globals';
import { toApiClientPath } from './image';

describe('toApiClientPath', () => {
  it('strips a leading /api/v1 prefix used by media summaries', () => {
    expect(toApiClientPath('/api/v1/exercise-media/thumb-1/content')).toBe('/exercise-media/thumb-1/content');
  });

  it('keeps paths that are already relative to apiRoot', () => {
    expect(toApiClientPath('/users/me/photo')).toBe('/users/me/photo');
  });

  it('normalizes absolute API URLs to apiRoot-relative paths', () => {
    expect(toApiClientPath('https://api.growventur.com/api/v1/exercise-media/thumb-1/content'))
      .toBe('/exercise-media/thumb-1/content');
  });
});
